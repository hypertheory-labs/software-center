# What issues there are

What the help desk promises the Software Center, and anyone else who listens. Nothing else is promised. The JSON is
camelCase, as System.Text.Json writes it for the web.

| Subject | Stream | Kept |
| --- | --- | --- |
| `help-desk.issues.{id}` | `HELP-DESK-ISSUES` | All of them, for good |

Nothing sends these yet: reporting an issue is the help desk's next plan.

One message for each issue, when it's reported. It never changes.

```json
{ "id": "0193a1c4-…", "titleId": "0193a1b2-…", "reportedBy": "mary", "reportedAt": "2026-12-05T10:30:00Z",
  "description": "It crashes when I save", "vip": true }
```

- **`id` is made by whoever reports it,** so reporting the same issue twice is one issue.
- **`reportedBy` is who the identity provider says they are** (its `sub`), not either side's id for them.
- **`vip` is whether they were one when they reported it.**
- What happens to an issue afterwards isn't promised yet.

---

*Published by the help desk (`hypertheory-labs/help-desk`), 2026-12-06. Until then it was half of a page the two apps
shared, from when they were in one repository. If you needed something it doesn't say, write it in a `.gaps.md` beside
your copy, and tell us.*
