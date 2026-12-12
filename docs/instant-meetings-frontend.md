# Frontend Implementation Prompt — Class-Level Instant Meetings

Implement the teacher and student experience in toeic-space-lms-fe. Use the current classroom ID, existing HTTP client, React Query hooks, custom controls, Vietnamese labels, notification client and design system. Keep the scheduled session list and its existing Meet behavior available independently.

## HTTP contract

Use the existing bearer JWT. All paths below include the gateway prefix. Send no body, teacher ID or scheduling fields. IDs are UUID strings and timestamps are UTC ISO 8601 strings.

- POST /classroom/api/v1/classes/{classId}/meetings/instant returns 200 with an Active meeting, newly created or reused. Requires a currently assigned, eligible Teacher with Google connected and an Active class.
- GET /classroom/api/v1/classes/{classId}/meetings/instant/active returns 200 with an Active meeting or 204 with an empty body. Map 204 to null. Available to the assigned Teacher, Admin (read only), or an actively enrolled, non-withdrawn student (JWT role User). The room is visible only while the class, creator assignment, eligibility and connection remain valid.
- POST /classroom/api/v1/classes/{classId}/meetings/{meetingId}/end returns 200 with the Ended meeting, including on repeat. Requires an assigned Teacher. Use the actual meeting ID so a stale tab cannot close a replacement.

Example creation response, also the GET shape (example identifiers and URL):
~~~json
{
  "id": "128a4c5a-d973-44df-a6a2-e220ced7ab4d",
  "classId": "9301c522-6250-5892-8175-699e89234559",
  "teacherId": "90b370e6-1b2d-40ee-97d8-d39e73428573",
  "status": "Active",
  "meetingUrl": "https://meet.google.com/abc-defg-hij",
  "createdAt": "2026-12-12T07:00:00Z",
  "endedAt": null,
  "canEnd": true,
  "conferenceEndConfirmed": false
}
~~~
The response fields are id, classId, teacherId and createdAt (string), status ("Active" | "Ended"), meetingUrl and endedAt (string | null), canEnd and conferenceEndConfirmed (boolean). GET returns canEnd=false for students and admins. Example end response:
~~~json
{
  "id": "128a4c5a-d973-44df-a6a2-e220ced7ab4d",
  "classId": "9301c522-6250-5892-8175-699e89234559",
  "teacherId": "90b370e6-1b2d-40ee-97d8-d39e73428573",
  "status": "Ended",
  "meetingUrl": null,
  "createdAt": "2026-12-12T07:00:00Z",
  "endedAt": "2026-12-12T08:00:00Z",
  "canEnd": false,
  "conferenceEndConfirmed": false
}
~~~
Active means the LMS room is open. A conference might not have started. End removes the LMS room first. Only true confirms Google accepted endActiveConference. Otherwise explain that LMS access has closed and the Google conference end is unconfirmed. Google controls admission and previously copied links can remain usable. Reconciliation runs every minute and detects disappearance after first observing an active conference. A never-used room or a conference entirely between polls may need manual LMS closure.

## UI and synchronization

1. In ClassLearningRoom replace the camera's session-selection flow with a single accessible camera action for connected teachers. Use the current class directly. Omit class/session selectors, title, duration, start time and extra setup. Keep settings available when disconnected. Hide creation and management from students and admins.
2. On click synchronously open a blank tab and clear its opener. Lock the action, show progress, POST once with automatic mutation retries disabled, then navigate the tab to the returned HTTPS Meet URL. If blocked, render a real user-clickable link with noopener noreferrer. Close the blank tab on error. Never log or persist links in analytics, browser storage or notification URLs.
3. Display the active room above scheduled sessions in Teacher Space and Student Space. Show join/rejoin, teacher copy link and end when canEnd. On successful end clear only the matching cached ID and refetch. Keep session Meet queries separate.
4. Key the active query by authenticated subject and class ID. Cancel stale reads before writing mutation results. Refetch on mount, focus, reconnect and every 20–30 seconds while visible, including when empty. Clear on access loss/logout. Revalidate after timeouts, pending responses and cross-tab changes. Render loading, empty and error states separately.
5. Reuse SignalR /notification/hubs/notifications through the gateway. The Notification Service sends NotificationCreated to enrolled students for both transitions. Teachers rely on mutation responses and refetches. Example event:
~~~json
{
  "id":"777cc12c-ec7e-4288-b377-78b76e942ffd",
  "title":"Giáo viên đã mở phòng Google Meet",
  "body":"Giáo viên đã mở phòng Google Meet. Lớp: TOEIC 650.",
  "type":"InstantMeetingStarted",
  "source":"Classroom",
  "relatedEntityId":"128a4c5a-d973-44df-a6a2-e220ced7ab4d",
  "navigationPath":"/my-classes/9301c522-6250-5892-8175-699e89234559?tab=learn&meetingId=128a4c5a-d973-44df-a6a2-e220ced7ab4d",
  "createdAt":"2026-12-12T07:00:01Z",
  "readAt":null,
  "isRead":false
}
~~~
The end type is InstantMeetingEnded with title “Phòng học trên LMS đã đóng” and the same navigation pattern. id is the notification UUID, relatedEntityId the meeting UUID. Title, body, type, source and createdAt are strings. General notification DTO allows nullable relatedEntityId, navigationPath and readAt (string or null), isRead is boolean. Deduplicate by notification ID. Parse the local class path, invalidate the active query for both events and navigate only on click. Late messages must never revive a stale link or end a newer room. Fetch current state on opening the destination.

## Connection and failures

Use existing useGoogleMeetStatus and connect flow. GET /classroom/api/v1/teachers/me/google-meet/status returns {connected:boolean,email:string|null,connectedAt:string|null}. POST /classroom/api/v1/teachers/me/google-meet/connect with no body returns {authorizationUrl:string}. Send the teacher through that URL, then refresh status on return/focus. The backend handles OAuth callback, redirect or JSON success. Reuse /teacher/settings. Keep Google credentials server-side.

Classroom errors use ProblemDetails, e.g.
~~~json
{"status":409,"title":"Conflict","detail":"Connect Google Meet.","instance":"/api/v1/classes/9301c522-6250-5892-8175-699e89234559/meetings/instant","code":"google_connection_required"}
~~~
status is numeric, title/detail/instance/code strings, optional errors is a map of field names to string arrays. Handle empty 401/403 authorization responses and gateway/network failures.

- 400 validation_error, 401 invalid_subject, 403 forbidden_class or teacher_not_eligible, 404 class_not_found or meeting_not_found. Refresh membership and clear inaccessible data.
- 409 invalid_state means creation requires an active class. For meeting_pending, poll GET with bounded backoff. A crashed reservation can take five minutes plus a scan to clear. Never loop POST. Refresh on concurrency_conflict or unique_constraint.
- 409 google_connection_required, credential_revoked or google_meet_scope_missing should offer connect/reconnect. For google_token_rejected (409) or google_meet_permission_denied (403), offer reauthorization and support if persistent. The existing scope is meetings.space.created.
- 503 google_not_configured, google_token_unavailable, google_meet_unavailable or 500 internal_error: show an actionable failure, refetch before manual retry. Google may have created an unpublished space after a timeout. Never fabricate a URL.

Verify connected/disconnected teachers, duplicate clicks, popup fallback, no sessions, student visibility, expired membership, notification navigation, delayed events, external ending, manual end with both confirmation values, and scheduled session regression. Run the frontend repo's lint, typecheck, tests and build. Report actual results.
