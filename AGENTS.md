# SwissCut working rules

Follow the user's local RTK instructions when available. Always apply the codex-hyperoptimizer skill when installed. Locate symbols first, read targeted sections, summarize diagnostics, and read full originals when required for accuracy. Never change model or reasoning effort.

## Permanent recovery policy

- Keep the current working tree usable. Preserve every published Git commit, branch history, tag and GitHub release. Use additive commits and fresh version tags. Never squash, rebase published work, force-push, replace an existing release asset, delete historical refs or rewrite remote history to save space.
- Before a risky edit, run `python tools/history.py save`. Check `python tools/history.py status`. Keep the local vault outside the project on a user-controlled data volume. Install the optional local hooks with `python tools/history.py install` on a new workstation. Never replace existing custom hooks.
- Snapshot the source, artwork, local project configuration and explicitly selected private assets. Never publish private files or the vault. Do not add recordings, weights, dependencies or build outputs to source Git. Store large local assets as verified content-addressed chunks. Leave the active originals independent of backups.
- Use incremental history. Do not accumulate timestamped full-project copies. Keep the most recent verified release and the immediately preceding verified release directly restorable. After tests, packaging, download checks and tagging succeed, run `python tools/history.py save`, then `python tools/history.py promote TAG` on the clean tagged commit. Failed updates must leave both previous pointers recoverable. Compress history without expiring snapshots or pruning Git history.
- Before any consolidation, measure storage, run the integrity check and restore into a fresh directory. Verify recovered bytes against the original. Only remove proven redundant copies with a documented reconstruction path. Never delete unique media, configurations, assets, source or project data. Do not hard-link editable assets to their backups. Report before and after usage, net change and restore instructions.
- Agent sessions should preserve existing local changes. Protect source media and existing outputs. Test both desktops and the CLI before release. See [history and recovery](docs/History.md).
