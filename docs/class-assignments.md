# Class Assignments

A class assignment gives an Assessment **test**, or a **practice set drawn for it**, to a class, with an availability window. Classroom owns the assignment; Assessment owns the content and every attempt. Students take the work in the exam room of the LMS frontend (`/practice/...`, ported from TOEIC Space); a separate practice app can be configured instead.

## Data

Table `ClassAssignments` (Classroom DB, migration `AddClassAssignments`):

| Column | Meaning |
|---|---|
| `ClassId` | FK to `Classes` (restrict) |
| `Kind`, `SourceId` | `Test` or `PracticeSet` + Assessment id. No cross-service FK |
| `SourceTitle`, `QuestionCount`, `DurationMinutes` | Snapshot read from Assessment when the source is linked |
| `Title`, `Instructions` | Teacher text (200 / 2000 chars) |
| `AvailableFrom`, `DueAt` | UTC. `DueAt` is optional and must be after `AvailableFrom` |
| `Status`, `PublishedAt` | `Draft` or `Published`; students only see `Published` |

Two kinds of assignment, matching the question bank: **Bài kiểm tra** (`Kind = Test`, a full test taken as an exam) and **Luyện tập** (`Kind = PracticeSet`).

### Practice draw

Giving a practice sends `practice: { part, levels, count }` instead of `sourceId`. Classroom asks Assessment to draw `count` random Active questions of the Part (5-200), from the published Level sets of the ticked levels (none = every question of the Part), **leaving out every question of the class's earlier practice assignments** (drafts included). Questions sharing a passage stay together, so the set can be a few questions larger. The drawn set (`PracticeSetKind.Assignment`) is published, read-only and hidden from catalogs; it becomes the assignment's `SourceId` and students take it whole (`selection = All`). Too few questions left: 409 `practice_pool_short`. A drawn practice cannot be swapped (`practice_redraw_required`); give a new one. Deleting an assignment returns its questions to the pool. Tests are not checked against earlier work.

## Rules

1. Staff = Admin or the class's **current** teacher (`forbidden_class`, 403). Changes require a `Draft` or `Active` class (`invalid_state`, 409).
2. The source must exist and be published in Assessment (`assignment_source_unavailable`, 400). Classroom checks it through Assessment's public detail endpoints, called anonymously, so only learner-visible content qualifies. It is re-checked on publish.
3. A published assignment keeps its source (`assignment_source_locked`, 409): unpublish first.
4. Students need an active enrollment (otherwise 404). Launching also needs a published assignment, `AvailableFrom <= now` and an `Active` class (`assignment_not_open`, 409). Late work stays allowed.
5. An attempt counts for an assignment when it targets the same source and starts at or after `AvailableFrom`; it is on time when it starts by `DueAt`. The gradebook and the student tab both apply this rule, so attempts need no class or assignment column.
6. Publishing notifies the class's active students (`LmsActivity.AssignmentPublished`, related id = class id).
7. Deleting removes the assignment only; attempts remain the student's practice history.

## API (through the gateway, prefix `/classroom`)

| Method | Route | Role | Result |
|---|---|---|---|
| GET | `/api/v1/classes/{classId}/assignments` | Admin, Teacher | `ClassAssignmentDto[]` (drafts included) |
| GET | `/api/v1/classes/{classId}/assignments/{assignmentId}` | Admin, Teacher | `ClassAssignmentDto` |
| POST | `/api/v1/classes/{classId}/assignments` | Admin, Teacher | 201 `ClassAssignmentDto` |
| PUT | `/api/v1/classes/{classId}/assignments/{assignmentId}` | Admin, Teacher | `ClassAssignmentDto` |
| PATCH | `/api/v1/classes/{classId}/assignments/{assignmentId}/status` | Admin, Teacher | `ClassAssignmentDto` |
| DELETE | `/api/v1/classes/{classId}/assignments/{assignmentId}` | Admin, Teacher | 204 |
| GET | `/api/v1/classes/{classId}/assignments/practice-pool?part=5&levels=2&levels=3` | Admin, Teacher | `{ available, levels: [{ level, targetScore, available }] }`, what is still drawable for the class |
| GET | `/api/v1/classes/me/enrolled/{classId}/assignments` | Student (`User`) | `StudentAssignmentDto[]` |
| GET | `/api/v1/classes/me/enrolled/{classId}/assignments/{assignmentId}/launch-url` | Student (`User`) | `{ url }` |

Body of POST/PUT: `{ title, instructions?, kind, sourceId, availableFrom, dueAt? }` (a new practice: `practice` instead of `sourceId`); POST also accepts `status` (default `Draft`). PATCH status: `{ status }`. Timestamps without an offset are taken as UTC.

The launch URL is `/practice/tests/{id}/exam` for a test and `/practice/parts/{id}` for a practice set: a relative LMS path by default, or absolute on `PracticeApp:BaseUrl` when that is set.

### Teacher workspace figures

| Method | Route | Role | Result |
|---|---|---|---|
| GET | `/api/v1/teachers/me/teaching-stats?classId=&from=&to=` | Teacher | Sessions planned / taught / upcoming / cancelled, minutes taught, attendance counts, assignments given and due in the period (no bounds = all time), for one current class or all of them |
| GET | `/api/v1/teachers/me/class-summaries` | Teacher | Per current class: students, sessions taught / planned, next session, assignments published / open |

A session counts as taught when it is Completed, or Scheduled and already ended. Archived and deleted classes are left out.

## Configuration (classroom-api)

| Setting | Env / compose | Purpose |
|---|---|---|
| `Assessment:BaseUrl` | `http://assessment-api:8080/` | Catalog checks (anonymous) and practice draws (`POST api/v1/practice-sets/pool`, `POST api/v1/practice-sets/draws`, with the teacher's token). 503 `assessment_unavailable` if unset or down |
| `PracticeApp:BaseUrl` | `PRACTICE_APP_URL` | Optional origin of a separate practice app; empty = LMS paths (503 `practice_app_unavailable` only if invalid) |

## Gradebook integration

`feature/class-gradebook-progress` reads assignments through `IClassAssignmentSource` (mock today). Its `ClassAssignmentRef` maps one to one: `Id`, `ClassId`, `Title`, `Kind`, `SourceId`, `AvailableFrom`, `DueAt`. Replace the mock with an adapter over `IClassAssignmentRepository.ListAsync(classId, publishedOnly: true)`. Both branches set `Assessment__BaseUrl` on classroom-api; keep one line when merging.

## Code

```text
Domain/        Entities/ClassAssignment.cs, Enums/AssignmentKind.cs, Enums/AssignmentStatus.cs
Application/   Features/Assignments/{Commands,Queries}/..., DTOs/Assignments, Services/ClassAccessService.cs,
               Interfaces/Services/{IAssessmentCatalogClient,IPracticeAppLinks}.cs
Infrastructure/Persistence/{Configurations,Repositories}/ClassAssignment*, Services/Assessment/*
API/Controllers/ClassAssignmentsController.cs, StudentClassAssignmentsController.cs
tests/Services/Classroom/ToeicSpace.Classroom.Tests/ClassAssignmentsTests.cs
```
