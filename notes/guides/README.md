# About these pages

Each one is our current thinking about a question somebody asked. Each has a date on it, because we may change our minds.

They aren't instructions. If you could take one back to your team and say "they said to do it this way", we've written it badly. You should come away with the question, what each answer costs, and what you'd have to find out where you work.

If you think one is wrong, or you'd choose differently, please [open an issue](https://github.com/hypertheory-labs/software-center/issues/new) or send a pull request. "That isn't how it is where I work" is a good one.

## Writing one

It starts with the discussion, which fits on about a screen:

1. **A question somebody really asked, in their words.** It's about a problem, and never about a library.
2. **A short answer,** for someone who reads no further.
3. **You might...** A table of what you could do, when you'd be right to, and what you'd pay. Every row costs something, ours included. If you can't think who'd be right to choose a row, leave it out.
4. **What we did,** and why that was right for us.
5. **What would change our minds.** Things that could really happen.
6. **What's true where you are?** Questions that only the reader can answer.

Then a line across the page, and how ours works, for anyone who wants it:

7. **The code,** quoted exactly, under a link to its file. `dotnet run notes/guides/Check.cs` checks that it still matches.
8. **Where ours is weak,** and what went wrong on the way, if something did. Only things that really happened.
9. **Is this still true?** The date, and how to check.

Try things before you write them down. While writing [what a test is for](what-a-test-is-for.md) we nearly said that our browser tests reach nothing on the internet, and they do.

## Not changed over yet

These three are older, and go straight to how ours works: [signing in and out](sign-in.md), [how a service knows who's asking](passing-on-who-you-are.md), and [stopping other people's scripts](content-security-policy.md).
