# For a pull request to the Wolverine docs

This file goes when that's sent. Everything else that was here is [an issue](https://github.com/hypertheory-labs/software-center/issues?q=is%3Aissue+is%3Aopen+label%3Acritter-stack).

## "Dev-time only" doesn't turn the compiler off

**Page:** https://wolverinefx.io/guide/codegen.html#recommended-pattern-dev-time-only (read 2026-12-02).
**Versions:** WolverineFx.RuntimeCompilation 6.67.0.

**What it says.** Reference the package for the whole project, "but only register it in development", with
`if (builder.Environment.IsDevelopment()) opts.UseRuntimeCompilation();`.

**What we saw.** Referencing the package registers it, as the same page says elsewhere. With the package there, no
call to `UseRuntimeCompilation()` at all, a Release build and `Production`, it still compiled handlers at runtime
(`TypeLoadMode.Dynamic`). So the `if` does nothing. What works is the next section's way: a `PackageReference` with
`Condition="'$(Configuration)' == 'Debug'"`. That also took about 33 MB off the build.

**What we'd suggest** (a PR, if they agree). Make the conditional reference the recommended way, and say that
`UseRuntimeCompilation()` is only needed when extension discovery is `ManualOnly`. Also, in "Optimized Workflow", a
comment says to use "Auto" in development and the code says `Dynamic`.
