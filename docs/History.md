# Source history and restore

GitHub retains the complete published history, tags and release downloads. Keep main fast-forward only. Local backup retention does not remove anything from GitHub. Never commit the backup vault or private editing projects.

## Local policy

Python 3.10+ and Git are required. The default vault is D:/AI-Skills/Backups/SwissCut on Windows when D: exists. Otherwise it is ~/.local/share/SwissCut-history. To choose another data volume, set SWISSCUT_HISTORY to an absolute directory outside the repository in every environment that runs Git. The vault is private local data, unencrypted. Limit access to the owner's account. A backup on the same drive protects against accidental edits, not drive loss. Use another drive for hardware failure protection.

Run from the source repository.

```text
python tools/history.py save
python tools/history.py install
python tools/history.py status
python tools/history.py verify
```

Install adds post-commit and post-merge hooks only in the active clone. It refuses existing custom hooks. Save explicitly before major changes or switching branches. Hooks do not run on every keystroke. Check status after a failure. New clones must install their own hooks.

Snapshots capture the working tree, including uncommitted application files. The vault fetches Git objects independently into a bare, packed repository. It pins each encountered branch and tag tip by object ID and stores named refs in compressed manifests. For files identical to existing small Git blobs it stores the object reference. Other bytes use 4 MiB SHA-256 chunks with compression where it saves space. Duplicate chunks are shared. Repeating an identical save reuses its manifest. The working originals are never hard-linked to the vault.

Build folders, dependencies, caches, temporary files, local tools, .git internals and work/ are excluded. The vault covers the SwissCut source project. It does not automatically collect independent video projects, downloaded weights, OS credentials, external media or installed software. To include specific private media projects under work, add one repository-relative file or directory per line to include.txt inside the **vault**, then save and verify. Keep large changing assets outside source Git. Use a dedicated data volume when adding a large library. An initial independent copy costs space. Modified regions are stored once per distinct chunk. Insertions may shift subsequent chunks.

## Release rotation

For an existing repository, bootstrap once with an already verified tag using `python tools/history.py bootstrap v0.2.0-alpha.1`. For each subsequent fully tested, published and verified release, run `python tools/history.py promote TAG` on its clean tagged commit. The stable and previous pointers rotate as one atomic file only after verification. Other snapshots retain their IDs. The hooks never promote unverified changes. There is no destructive expiry task.

## Restore without overwriting

Choose an unused destination. Commands restore independent files with local Git history at the recorded commit. An unfinished working snapshot may have uncommitted differences. GitHub credentials and remotes are deliberately not copied.

```text
python tools/history.py restore latest ../SwissCut-working
python tools/history.py restore stable ../SwissCut-stable
python tools/history.py restore previous ../SwissCut-previous
python tools/history.py restore SNAPSHOT_ID ../SwissCut-historical
```

Use the timestamp prefix printed by status if unique. If the source folder is unavailable, run history.py from the vault with the same store setting. For a published version use a fresh Git worktree, for example `git worktree add --detach ../SwissCut-02 v0.2.0-alpha.1`. Substitute any commit ID to retrieve earlier code. Use the corresponding GitHub release for packaged binaries. For an offline Git restore, clone the bare history.git with --mirror --no-local into a new empty location and add a detached worktree at an archived commit ID listed by status. Never reset the active checkout for recovery.

The automated test `python tests/history_test.py` uses a disposable project. It verifies duplicate chunks, archive integrity, pointer rotation, restore collision refusal, failed updates and corruption detection.
