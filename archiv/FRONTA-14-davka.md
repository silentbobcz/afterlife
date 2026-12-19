# AFTERLIFE • 1.0

19 December 2026. Working branch `afterlife-1.0` from main. Next free numbers S7 O52 F20.
Closed locally on 19 December. F16–F19 passed review and integration, 750 tests, WPF command and dialog checks, full and Offline win-x64 builds. Live game and Nexus checks remain open. No tag or publication.

## F16 • Deployment and library

1. Protect restored modlist.txt, maintain recovery on failed follow-up, isolate invalid scan paths.
2. Verify sources before writes, repair duplicate imports, add Library Doctor with exact recovery from archives and Nexus.
3. Test recovery, damaged packages and scan. Use the existing UI.

## F17 • Updates and collections

1. Protect other profiles on collection removal and revision changes, handle independent add-ons and cancelled imports.
2. Isolate update queues and target profiles, prevent unintended applies, report file-specific outcomes.
3. Add per-profile version locks including bulk actions, collection updates and cleanup. Test the new rules.

## F18 • Restore and compare

1. Save a working profile with precise versions, build, overrides and order, protect referenced packages and show retained size.
2. Preview and restore with checks, compare profiles and transfer selected changes into a copy.
3. Test retention and round trips. Use existing dialogs.

## F19 • Integration

1. Protect interrupted library moves, FIXER ownership and duplicate decisions. Add Crash Hunter with isolated profiles and dependency-aware tests.
2. Connect commands, update copy and guides, prepare visual proposals separately.
3. Run regression tests, independent review, build both editions. Do not publish.
