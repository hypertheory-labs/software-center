# The help desk and the Software Center

What each promises the other. Neither may count on anything else, and changing this page is a plan of its own
(`plans/2026-12-05-tulle.md`). The JSON is camelCase, as System.Text.Json writes it for the web.

| Subject | Stream | From | To | Kept |
| --- | --- | --- | --- | --- |
| `software-center.titles.{id}` | `SOFTWARE-CENTER-TITLES` | Software Center | Help desk | The latest for each title |
| `help-desk.issues.{id}` | `HELP-DESK-ISSUES` | Help desk | Software Center | All of them, for good |

The Software Center sends the first, from `HelpDeskBridge`. Nobody sends the second yet.

## What software there is

One message for each title, and a newer one replaces it. Read the stream from the start, and you have the list as it is
now.

```json
{ "id": "0193a1b2-…", "version": 3, "title": "Rider", "release": "2026.3", "vendor": "JetBrains", "supported": true }
```

- **Only what's approved.** Something waiting for a manager, or turned down, is never sent.
- **A retired title is the same message, with `"supported": false`.** Everything else stays, because there may be issues
  about it. Nothing is ever deleted.
- **`version` only goes up.** If an older one arrives after a newer one, keep the newer.
- **`release`** is a version, like "2026.3", not a date.

## What issues there are

One message for each issue, when it's reported. It never changes.

```json
{ "id": "0193a1c4-…", "titleId": "0193a1b2-…", "reportedBy": "mary", "reportedAt": "2026-12-05T10:30:00Z",
  "description": "It crashes when I save", "vip": true }
```

- **`id` is made by whoever reports it,** so reporting the same issue twice is one issue.
- **`reportedBy` is who the identity provider says they are** (its `sub`), not either side's id for them.
- **`vip` is whether they were one when they reported it.**
- What happens to an issue afterwards isn't promised yet.
