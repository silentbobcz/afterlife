# Runtime log review

Choose **Tools → Diagnostics → Review runtime logs**. You can do this even if redscript compiled successfully. The review reads the newest standard RED4ext log and the two CET logs, `cyber_engine_tweaks.log` and `scripting.log`. It reads up to the last 512 KiB per file. Missing, unreadable and old logs have separate messages. A missing entry cannot rule out a problem.

**Local evidence** shows the packages that supplied a DLL or Lua file named on an error line. A file can report an error caused by a missing dependency. Reproduce the issue with Crash Hunter before drawing a conclusion. The review never changes the profile. A plain name, an informational line or an ambiguous file match does not identify a package.

The time limit is the later of the last APPLY and the last launch tracked by this session. With a time limit, earlier files and earlier or undated error lines are skipped. Without a time limit, the session is labelled unknown. Extremely long lines are skipped too.

**Copy summary** puts only the clipboard preview on the clipboard, including counts and numeric Nexus mod IDs where available. Review those IDs before sharing. Names, file paths and raw log lines stay out of this summary. Nothing is sent. **Analyze redscript error** has its own detailed preview for compiler errors and requires an explicit selection to switch off a mod.
