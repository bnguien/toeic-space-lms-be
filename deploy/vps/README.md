# TOEICSpace LMS on this VPS: runbook

```
Internet -> (later: Cloudflare proxy/WAF) -> host nginx :80/:443
              |- /                    React SPA   /var/www/toeicspace-lms/current -> releases/<ts>-<sha>
              `- /identity|/classroom|/content|/assessment|/notification/  -> 127.0.0.1:15050 (YARP gateway)
                                                       -> identity/classroom/content/assessment/notification APIs
                                                       -> MySQL 8.4 x5, RabbitMQ, Redis (docker networks only)
```

| Path | What |
|---|---|
| `/opt/toeicspace-lms/.env` | Production config and secrets (chmod 600, owner `deploy`). |
| `/opt/toeicspace-lms/docker-compose.server.yml` | VPS overrides: GHCR images, 127.0.0.1 binds, memory limits, log rotation. |
| `/opt/toeicspace-lms/app` | Symlink to the source tree of the running commit (`src/sha-<sha>`); holds `docker-compose.yml`, `docker-compose.production.yml`, `scripts/docker-migrate.sh`. |
| `/opt/toeicspace-lms/deploy.sh` | Backend deploy (pull, migrate, up, health check, rollback). |
| `/opt/toeicspace-lms/backup.sh` | Nightly DB backup (cron `/etc/cron.d/toeicspace-lms-backup`, 03:15 server time (UTC)). |
| `/opt/toeicspace-lms/state/` | `current_tag`, `previous_tag`, `history.log`, deploy lock. |
| `/opt/toeicspace-lms/secrets/ghcr.env` | Optional GHCR pull credential (see below). |
| `/var/backups/toeicspace-lms/` | `<UTC stamp>/<service>.sql.gz` + `env.backup`, 14 days. |
| `/etc/nginx/sites-available/toeicspace-lms` | Site (default_server), snippets in `/etc/nginx/snippets/toeicspace-lms/`. |

Compose shortcut (as `deploy` or root):

```bash
lms() { docker compose -p toeicspace-lms --project-directory /opt/toeicspace-lms/app --env-file /opt/toeicspace-lms/.env \
  -f /opt/toeicspace-lms/app/docker-compose.yml -f /opt/toeicspace-lms/app/docker-compose.production.yml \
  -f /opt/toeicspace-lms/docker-compose.server.yml --profile full "$@"; }
export LMS_IMAGE_TAG=$(cat /opt/toeicspace-lms/state/current_tag)
lms ps; lms logs --tail 100 identity-api
```

Always export `LMS_IMAGE_TAG` (or the compose file falls back to `:main`). Never run `down -v` (deletes DB volumes).

## Deploy

Normal path: push to `main` -> GitHub Actions builds/tests, pushes `ghcr.io/bnguien/toeic-space-lms-be-<svc>:sha-<short>`
and `:main`, uploads the source tarball, then runs `deploy.sh <sha>` over SSH as `deploy`.

By hand (same thing):

```bash
# from a checkout of the commit
git archive --format=tar.gz <sha> | ssh deploy@<vps> "cat > /opt/toeicspace-lms/incoming/src-<short>.tar.gz"
ssh deploy@<vps> /opt/toeicspace-lms/deploy.sh <sha>            # add --build to build on the VPS instead of pulling
```

`deploy.sh`: pull images (falls back to images already present, then to a local build) -> start DBs/RabbitMQ/Redis ->
`migrations All` (EF, forward-only) -> `up -d` -> health check through nginx (SPA 200, `/identity/api/auth/login` 400,
`/notification/health` 200, other prefixes non-5xx, no restarting containers) -> on failure roll back to `previous_tag`.

Frontend: GitHub Actions uploads `dist/` to `/var/www/toeicspace-lms/releases/<UTC ts>-<sha>/` and atomically switches
`current`. The last 5 releases are kept.

## Rollback

Backend (images and source of the last 5 successful deploys stay on the host):

```bash
cat /opt/toeicspace-lms/state/history.log
ssh deploy@<vps> /opt/toeicspace-lms/deploy.sh sha-<previous> --no-migrate
```

EF migrations are not reverted. If the newer release added a migration the old code cannot live with, restore the
pre-deploy backup (below) or write a down-migration.

Frontend:

```bash
ls -1t /var/www/toeicspace-lms/releases/
ln -sfn /var/www/toeicspace-lms/releases/<older> /var/www/toeicspace-lms/current.tmp && \
  mv -Tf /var/www/toeicspace-lms/current.tmp /var/www/toeicspace-lms/current
```

## Backups and restore

```bash
/opt/toeicspace-lms/backup.sh                       # ad-hoc backup (root)
ls /var/backups/toeicspace-lms/
# restore ONE database (stop its API first so nothing writes during the restore)
lms stop classroom-api
gunzip -c /var/backups/toeicspace-lms/<stamp>/classroom.sql.gz | docker exec -i toeicspace-lms-classroom-db-1 \
  sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" exec mysql -uroot "$MYSQL_DATABASE"'
lms up -d classroom-api
```

The dumps contain `DROP TABLE IF EXISTS`, so a restore replaces the tables in that database. Copy backups off the
VPS regularly (e.g. `rsync -a root@<vps>:/var/backups/toeicspace-lms/ ./lms-backups/`); a disk loss takes them too.
`env.backup` holds the DB passwords that match the volumes: keep it with the dumps, treat it as a secret.

## GHCR pull credential

CI pushes images to GHCR. If the packages are private, the VPS needs a read-only credential:

* either make the six `toeic-space-lms-be-*` packages public (GitHub -> Packages -> Package settings -> Change visibility), or
* create a fine-grained/classic PAT with only `read:packages`, then on the VPS:
  ```bash
  install -m 600 -o deploy -g deploy /dev/null /opt/toeicspace-lms/secrets/ghcr.env
  printf 'GHCR_USER=<github-user>\nGHCR_TOKEN=<pat>\n' > /opt/toeicspace-lms/secrets/ghcr.env
  ```
  `deploy.sh` logs in with it on every deploy. Without either, deploys still work but build on the VPS (~10 min).

## Enable HTTPS (Cloudflare) and switch to the subdomain

1. Cloudflare DNS: `A  <lms-sub>  180.93.124.165`, Proxy status **Proxied** (orange cloud).
2. SSL/TLS -> Origin Server -> Create Certificate (RSA 2048, hostnames `<lms-sub>.<domain>`, 15 years).
   On the VPS:
   ```bash
   install -d -m 755 /etc/ssl/cloudflare
   nano /etc/ssl/cloudflare/lms.pem    # paste "Origin Certificate"
   nano /etc/ssl/cloudflare/lms.key    # paste "Private Key"
   chmod 644 /etc/ssl/cloudflare/lms.pem; chmod 600 /etc/ssl/cloudflare/lms.key
   ```
3. `/etc/nginx/sites-available/toeicspace-lms`: replace the `:80` server with the commented redirect server, uncomment
   the `:443` server and set its `server_name`. In `/etc/nginx/snippets/toeicspace-lms/locations.conf` delete the line
   `include /etc/nginx/snippets/toeicspace-lms/http-phase.conf;`. In `/etc/nginx/nginx.conf` uncomment
   `include /etc/nginx/snippets/cloudflare-realip.conf;`. Then `nginx -t && systemctl reload nginx`.
4. `/opt/toeicspace-lms/.env`:
   ```
   LMS_PUBLIC_BASE_URL=https://<lms-sub>.<domain>
   REFRESH_COOKIE_NAME=__Secure-ts_rt
   ```
   (Google Meet, when configured: `GOOGLE_MEET_REDIRECT_URI=https://<lms-sub>.<domain>/classroom/api/v1/teachers/me/google-meet/callback`.)
   Apply: `lms up -d identity-api classroom-api` (with `LMS_IMAGE_TAG` exported). Users log in again once.
5. Cloudflare: SSL/TLS mode **Full (strict)**; Edge Certificates: Always Use HTTPS on, Min TLS 1.2; optionally HSTS.
   WebSockets are on by default (SignalR needs them). Cloudflare's proxy caps uploads at 100 MB on Free/Pro plans,
   so assignment files above that need a higher plan or a non-proxied upload host.
6. Optional hardening once everything goes through Cloudflare: allow 80/443 only from Cloudflare ranges in UFW, or
   enable Authenticated Origin Pulls (commented in the 443 block). This ends bare-IP access.

## Ports and firewall

UFW allows 22, 80, 443, 8443 (drivebackup). Docker-published ports bypass UFW, so every LMS port is either unpublished
or bound to 127.0.0.1: gateway `127.0.0.1:15050`, RabbitMQ UI `127.0.0.1:15672`
(`ssh -L 15672:127.0.0.1:15672 root@<vps>`). DBs, Redis and AMQP are only on the `backend-network`.

## SeasonedAgents (AI assistant) link over WireGuard

```
LMS VPS 10.77.0.2 (180.93.124.165) <== wg0, UDP 51820, PSK ==> StudyChill VPS 10.77.0.1 (103.252.92.138)
identity-api --(docker MASQUERADE)--> http://10.77.0.1:18010  (studychill host nginx, allow 10.77.0.0/24, deny all)
                                         -> 127.0.0.1:18011 -> seasonedagents-backend:8010
seasonedagents-hub ---------------------> http://10.77.0.2     (this host nginx; LMS SPA + API)
```

* `systemctl status wg-quick@wg0` / `wg show` on both hosts (enabled at boot). Config + keys: `/etc/wireguard/wg0.*` (600).
* UFW: here `51820/udp` only from 103.252.92.138; on studychill `51820/udp` only from 180.93.124.165 and
  `18010/tcp` only `in on wg0 from 10.77.0.2` (no public rule).
* On studychill, sa-backend gets its loopback port from `Workspace/docker-compose.lms-link.yml` (git-ignored via
  `.git/info/exclude`). Recreate sa-backend WITH it, or the link drops:
  `docker compose -f Workspace/docker-compose.vps.yml -f Workspace/docker-compose.lms-link.yml up -d sa-backend`.
  SA's own `Deploy.sh` uses only the vps file: re-run the command above after every SA deploy.
* `.env` keys (wired into identity-api by docker-compose.server.yml; inert until integration/teacher-ai is deployed):
  `SEASONED_AGENTS_BASE_URL=http://10.77.0.1:18010/`, `SEASONED_AGENTS_CLIENT_KEY` (hvk_ key of ORG-TOEIC client
  "TOEIC Space"), `AGENT_ACCESS_KEY_SHA256` (sha256 of the `tsa_` key in the SA vault, org ORG-TOEIC / toolkit
  toeic_space), `AGENT_ACCESS_SUBJECT_ID` (random UUID), `SEASONED_AGENTS_TEACHER_CLIENT_KEY` (empty: the deployed
  SA has no teacher lane yet).
* Changing secrets without echoing them: pipe `KEY=VALUE` lines into `/opt/toeicspace-lms/set-env.py`
  (prints names and last 4 characters), then `lms up -d identity-api`.

## Where these files come from

The versioned copies live in the backend repo under `deploy/vps/`:

| Repo file | Installed at |
|---|---|
| `deploy/vps/deploy.sh`, `backup.sh`, `build-env.py`, `set-env.py`, `docker-compose.server.yml`, `README.md` | `/opt/toeicspace-lms/` |
| `deploy/vps/mysql/lms.cnf` | `/opt/toeicspace-lms/mysql/lms.cnf` |
| `deploy/vps/cron.toeicspace-lms-backup` | `/etc/cron.d/toeicspace-lms-backup` |
| `deploy/vps/nginx/nginx.conf` | `/etc/nginx/nginx.conf` (nginx.org stable package) |
| `deploy/vps/nginx/toeicspace-lms.site.conf` | `/etc/nginx/sites-available/toeicspace-lms` (symlinked in `sites-enabled/`) |
| `deploy/vps/nginx/snippets/**` | `/etc/nginx/snippets/` |

CI does not overwrite them on the server; copy changes by hand (`nginx -t` before reloading).
`build-env.py` builds `.env` once from a developer `.env` (external keys) plus freshly generated production secrets.
