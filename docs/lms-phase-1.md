# Môi trường phát triển LMS

## Environment isolation before first launch

- Start from the LMS .env.example. Its Compose project name scopes default container, network and volume names. Its published ports are offset from upstream by 10000 and its five database names use the LMS namespace. Verify port availability on the development host. Keep internal container ports unchanged.
- Provision separate MySQL volumes and credentials for each service, including the Identity and Classroom Hangfire stores. Point the migration profile and any EF or seed commands exclusively at these databases. Use separate Redis and RabbitMQ resources.
- Supply fresh JWT, OTP, internal API and bootstrap credentials. Review inherited UserSecretsId values, key-generation scripts, RunLocal.py, launch profiles, Postman URLs and gateway development upstreams before local execution. Set LMS-only JWT issuer/audience, CORS origins, gateway host and downstream URLs.
- Configure Google Meet OAuth, R2, SMTP and a trusted frontend origin for each environment.
- The inherited CI workflow is archived at reference/ci.yml.disabled. Review registry destinations and deployment settings before enabling automation. Local scripts and legacy deployment guides assume upstream infrastructure.

## Independent Git setup

From the LMS directory in a shell with writable Git metadata, run the following. Create an empty GitHub repository named toeic-space-lms-be under the intended owner first. Replace OWNER with that account. Review the staged files before committing.

```sh
git init -b main
git add .
git diff --cached --stat
git commit -m "Extract TOEICSpace LMS backend baseline"
git remote add origin git@github.com:OWNER/toeic-space-lms-be.git
git remote -v
```
