# What software there is

What the Software Center promises the help desk, and anyone else who listens. Nothing else is promised. The JSON is
camelCase, as System.Text.Json writes it for the web.

| Subject | Stream | Kept |
| --- | --- | --- |
| `software-center.titles.{id}` | `SOFTWARE-CENTER-TITLES` | The latest for each title |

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

---

*Published by the Software Center (`hypertheory-labs/software-center`), 2026-12-06. Until then it was half of a page
the two apps shared, from when they were in one repository. If you needed something it doesn't say, write it in a
`.gaps.md` beside your copy, and tell us.*
