<h1 align="center">TOEICSpace LMS — Backend</h1>

<p align="center">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-10.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" />
  <img alt="ASP.NET Core" src="https://img.shields.io/badge/ASP.NET%20Core-10.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" />
  <img alt="MySQL" src="https://img.shields.io/badge/MySQL-8.4-4479A1?style=for-the-badge&logo=mysql&logoColor=white" />
  <img alt="RabbitMQ" src="https://img.shields.io/badge/RabbitMQ-FF6600?style=for-the-badge&logo=rabbitmq&logoColor=white" />
  <img alt="Redis" src="https://img.shields.io/badge/Redis-DC382D?style=for-the-badge&logo=redis&logoColor=white" />
  <img alt="Docker" src="https://img.shields.io/badge/Docker-2496ED?style=for-the-badge&logo=docker&logoColor=white" />
</p>

Backend for **TOEICSpace LMS**: a TOEIC Listening & Reading learning platform combined with a Learning Management System for language centers.

It is a set of ASP.NET Core microservices behind a YARP API Gateway. Each service owns its MySQL database, and the services talk to each other asynchronously over RabbitMQ (MassTransit). The frontend (React + Vite) lives in a separate repository.

> Scope: TOEIC Listening & Reading. Speaking and Writing are not included.

## Contents

- [Architecture](#architecture)
- [Services](#services)
- [Tech stack](#tech-stack)
- [Repository layout](#repository-layout)
- [Getting started](#getting-started)
- [Running with Docker Compose](#running-with-docker-compose)
- [Running a service with dotnet](#running-a-service-with-dotnet)
- [Database migrations](#database-migrations)
- [Testing](#testing)
- [CI/CD and deployment](#cicd-and-deployment)
- [Documentation](#documentation)
- [Contributing](#contributing)

## Architecture

```text
             Client (React SPA)
                    │
                    ▼
        API Gateway (YARP)  ── /identity  /classroom  /content  /assessment  /notification
                    │
   ┌────────────┬───┴────────┬─────────────┬───────────────┐
   ▼            ▼            ▼             ▼               ▼
Identity    Classroom     Content      Assessment     Notification
   │            │            │             │               │
 MySQL        MySQL        MySQL         MySQL           MySQL
   └────────────┴──── RabbitMQ (MassTransit) ─────┴───────────────┘
                 Redis: cache, rate limits, SignalR backplane
```

- **Gateway** — the only public backend endpoint. Routes by path prefix, validates JWTs, applies rate limits.
- **Database per service** — five MySQL 8.4 databases; no service reads another service's tables.
- **Messaging** — integration events over RabbitMQ through `ToeicSpace.BuildingBlocks.Messaging`.
- **Realtime** — SignalR hubs (Classroom, Messaging, Notification) scaled out with a Redis backplane.
- **Clean Architecture per service** — `API` → `Application` (MediatR, FluentValidation) → `Domain` ← `Infrastructure` (EF Core, Pomelo MySQL).

## Services

| Service | Gateway prefix | Responsibility |
|---|---|---|
| **Identity** | `/identity` | Authentication (JWT RS256, refresh tokens, OTP, password recovery), users, roles and permissions, center-issued accounts, teacher/student management, teacher assistant relay. |
| **Classroom** | `/classroom` | Centers, rooms, classes, enrollments, schedules and sessions, attendance, assignments, materials, posts, gradebook (Excel export), student workspace, teacher–student messaging, Google Meet / instant meetings. |
| **Content** | `/content` | Vocabulary library and learning, grammar roadmap, dictation, bilingual news, video learning, dictionary/speech, uploads. |
| **Assessment** | `/assessment` | TOEIC question bank (Parts 1–7), passages, practice sets, tests and attempts, scoring, practice progress, media delivery. |
| **Notification** | `/notification` | In-app notifications stored in MySQL and pushed in realtime over SignalR. |

Shared code lives in `src/BuildingBlocks` (`BuildingBlocks`, `.Messaging`, `.Security`, `.Storage` for S3-compatible / Cloudflare R2 storage).

## Tech stack

| Area | Technology |
|---|---|
| Runtime | .NET 10, ASP.NET Core |
| Gateway | YARP Reverse Proxy |
| Data | MySQL 8.4, EF Core 9 + Pomelo |
| Messaging | RabbitMQ, MassTransit |
| Cache / realtime | Redis, SignalR |
| Application | MediatR, FluentValidation |
| Background jobs | Hangfire (MySQL storage) |
| Storage | AWS S3 SDK (Cloudflare R2) |
| API docs | Swagger / OpenAPI (Swashbuckle) |
| Infra | Docker, Docker Compose, GitHub Actions, GHCR, Nginx |

## Repository layout

```text
.
├── src/
│   ├── ApiGateways/ToeicSpace.ApiGateway/     # YARP gateway
│   ├── BuildingBlocks/                         # Shared libraries
│   ├── Services/
│   │   ├── Identity/                           # *.API / *.Application / *.Domain / *.Infrastructure
│   │   ├── Classroom/
│   │   ├── Content/
│   │   ├── Assessment/
│   │   └── Notification/
│   └── WebApps/ToeicSpace.Web/                 # Razor Pages sample web app
├── tests/
│   ├── Services/                               # Service-level tests (Classroom, Content, Identity, Notification)
│   ├── UnitTests/                              # Domain / Application unit tests
│   └── api/                                    # Postman collections (Newman)
├── scripts/                                    # Local run, migration, seed and data-pipeline scripts
├── data/                                       # Seed / source data
├── deploy/vps/                                 # Production deploy, backup and Nginx config
├── docs/                                       # Feature, setup and migration docs
├── docker-compose.yml                          # Local environment (profiles)
├── docker-compose.production.yml               # Production override: only the gateway is published
└── ToeicSpace.slnx
```

See [docs/folder-structure.md](docs/folder-structure.md) for details.

## Getting started

### Prerequisites

- [.NET SDK 10.x](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (Linux containers)
- Git
- Node.js (only for the Newman API tests) and Python 3 (only for the helper scripts)

### Setup

```bash
git clone https://github.com/bnguien/toeic-space-lms-be.git
cd toeic-space-lms-be
cp .env.example .env
```

Fill in `.env` before starting anything: database credentials for the five services, RabbitMQ / Redis, JWT settings (`JWT_ISSUER`, `JWT_AUDIENCE`, `JWT_PRIVATE_KEY`, `JWT_PUBLIC_KEY`), `IDENTITY_OTP_HMAC_SECRET`, and the storage / email settings for the features you use. An RS256 key pair can be generated with `scripts/GenerateJwtKeys.cs`.

> Never commit `.env`. Production secrets live only on the server.

```bash
dotnet restore ToeicSpace.slnx
dotnet build ToeicSpace.slnx
```

## Running with Docker Compose

The local environment uses Compose **profiles**: each profile starts a service together with its database, the infrastructure it needs and the API Gateway.

| Profile | Starts |
|---|---|
| `identity` | Identity API + DB, RabbitMQ, Redis, Gateway |
| `classroom` | Classroom API + DB, Identity API + DB, RabbitMQ, Redis, Gateway |
| `content` | Content API + DB, RabbitMQ, Gateway |
| `assessment` | Assessment API + DB, Gateway |
| `notification` | Notification API + DB, RabbitMQ, Redis, Gateway |
| `full` | Everything above |
| `notification-scale` | A second Notification replica (to test the Redis backplane) |
| `tools` | The one-off `migrations` container |

```bash
# Start one profile
docker compose --profile identity up -d --build

# Start the whole backend
docker compose --profile full up -d --build

# Status and logs
docker compose --profile full ps
docker compose --profile full logs -f identity-api

# Validate the configuration
docker compose --profile full config --quiet

# Stop (keeps data volumes)
docker compose --profile full down
```

> Do not use `down -v` unless you really want to delete the database volumes.

`scripts/start-lms.sh` starts the databases, waits for them, runs all migrations and then starts the full stack in one step (variables must be exported in the shell, or pass `--env-file .env`). A Vietnamese walkthrough is in [docs/LMS_DOCKER_SETUP_VI.md](docs/LMS_DOCKER_SETUP_VI.md).

### Local endpoints

| Endpoint | URL |
|---|---|
| API Gateway (Docker) | `http://localhost:15050` (`API_GATEWAY_PORT`) |
| Service through the gateway | `http://localhost:15050/<prefix>/...` (e.g. `/identity/api/auth/login`) |
| Swagger of a service (Development) | `http://localhost:<SERVICE_API_PORT>/swagger` |
| RabbitMQ management | `http://localhost:<RABBITMQ_MANAGEMENT_PORT>` |

Service and infrastructure ports come from `.env` and are bound to `127.0.0.1` by default (`LMS_PRIVATE_BIND_ADDRESS`).

## Running a service with dotnet

Run an API with hot reload while the databases and broker run in Docker:

```bash
dotnet watch --project src/Services/Identity/ToeicSpace.Identity.API run
```

Default `launchSettings.json` ports:

| Project | HTTP |
|---|---|
| ApiGateway | `5050` |
| Identity.API | `5086` |
| Classroom.API | `5027` |
| Content.API | `5218` |
| Assessment.API | `5237` |
| Notification.API | `5220` |

`scripts/RunLocal.py` builds and runs several APIs at once with the same settings Compose would give them:

```bash
python scripts/RunLocal.py restart   # stop → build → start identity, assessment, classroom, content
python scripts/RunLocal.py status
```

## Database migrations

Migrations are **never** applied on API startup. Run them explicitly through the `tools` profile:

```bash
# All services
docker compose --profile tools run --rm migrations All

# One service: Identity | Classroom | Assessment | Content | Notification
docker compose --profile tools run --rm migrations Classroom
```

Adding a migration (example for Classroom):

```bash
dotnet ef migrations add <Name> \
  --project src/Services/Classroom/ToeicSpace.Classroom.Infrastructure \
  --startup-project src/Services/Classroom/ToeicSpace.Classroom.Infrastructure \
  --context ClassroomDbContext
```

Migrations are forward-only. Reviewed SQL scripts and notes are kept in [docs/migrations](docs/migrations).

## Testing

```bash
# Unit and service tests in the solution
dotnet test ToeicSpace.slnx

# Classroom tests (not part of ToeicSpace.slnx yet)
dotnet test tests/Services/Classroom/ToeicSpace.Classroom.Tests

# Classroom API tests with Newman (needs a running stack)
npm install
npm run test:classroom-api
```

Notification tests need MySQL, RabbitMQ and Redis; CI starts them in isolated containers (see `.github/workflows/ci.yml`).

## CI/CD and deployment

GitHub Actions ([ci.yml](.github/workflows/ci.yml)) runs on pushes and pull requests to `main` and `develop`:

1. Restore, build and test the solution and the Classroom tests.
2. Run Notification integration tests against MySQL, RabbitMQ and Redis.
3. Generate idempotent EF Core migration scripts for every service.
4. Build the Docker image of every service and the gateway.
5. On `main` only: push images to GHCR (`:sha-<short>`, `:main`) and deploy to the VPS.

On the server, `deploy/vps/deploy.sh` pulls the images, runs migrations, starts the stack, health-checks it through Nginx and rolls back to the previous tag on failure. Only the gateway is published (`docker-compose.production.yml`). The runbook — backup, rollback, Nginx and secrets — is in [deploy/vps/README.md](deploy/vps/README.md).

## Documentation

| Topic | Document |
|---|---|
| Development guide | [DEVELOPMENT_GUIDE.md](docs/DEVELOPMENT_GUIDE.md) |
| Docker setup | [DOCKER_SETUP.md](docs/DOCKER_SETUP.md), [LMS_DOCKER_SETUP_VI.md](docs/LMS_DOCKER_SETUP_VI.md) |
| Folder structure & conventions | [folder-structure.md](docs/folder-structure.md), [coding-conventions.md](docs/coding-conventions.md) |
| Git workflow & commits | [GITFLOW_WORKFLOW.MD](docs/GITFLOW_WORKFLOW.MD), [COMMIT_GUIDELINES.md](docs/COMMIT_GUIDELINES.md) |
| Authentication & users | [AUTHENTICATION.md](docs/AUTHENTICATION.md), [PASSWORD_RECOVERY.md](docs/PASSWORD_RECOVERY.md), [USER_MANAGEMENT.md](docs/USER_MANAGEMENT.md) |
| LMS / Classroom | [lms-handoff.md](docs/lms-handoff.md), [manage-classes.md](docs/manage-classes.md), [class-assignments.md](docs/class-assignments.md), [classroom-posts.md](docs/classroom-posts.md), [classroom-google-meet.md](docs/classroom-google-meet.md), [teacher-student-messaging.md](docs/teacher-student-messaging.md) |
| Content | [vocabulary.md](docs/vocabulary.md), [grammar.md](docs/grammar.md), [dictation.md](docs/dictation.md), [news.md](docs/news.md), [video.md](docs/video.md), [CONTENT_FORMAT.md](docs/CONTENT_FORMAT.md) |
| Assessment | [practice-exam-flow.md](docs/practice-exam-flow.md), [PBL-26-practice-sets.md](docs/PBL-26-practice-sets.md) |
| Notification | [notification-service.md](docs/notification-service.md) |
| Teacher assistant | [teacher-assistant.md](docs/teacher-assistant.md) |
| Storage | [CLOUDFLARE_R2_SERVICE_GUIDE.md](docs/CLOUDFLARE_R2_SERVICE_GUIDE.md) |
| Analytics | [analytics-catalog.md](docs/analytics-catalog.md) |
| Production | [deploy/vps/README.md](deploy/vps/README.md), [TOEICSPACE_GOOGLE_MEET_PRODUCTION_DEPLOYMENT.md](docs/TOEICSPACE_GOOGLE_MEET_PRODUCTION_DEPLOYMENT.md) |

## Contributing

1. Branch from `develop` following [GITFLOW_WORKFLOW.MD](docs/GITFLOW_WORKFLOW.MD) (`feature/<name>` from `develop`; `hotfix/...` from `main`).
2. Write commits in Conventional Commits style, e.g. `feat(classroom): ...`, `fix(identity): ...` — see [COMMIT_GUIDELINES.md](docs/COMMIT_GUIDELINES.md).
3. Make sure `dotnet build` and `dotnet test` pass, and add a migration plus a note in `docs/migrations` when the schema changes.
4. Open a pull request; CI must be green before merging.
