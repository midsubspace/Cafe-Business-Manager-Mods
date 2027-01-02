# Nexus publishing policy

One public mod page, independently versioned files.

| Component | Category | Nexus file ID |
|---|---|---|
| Cafe Mod Manager | main | Pending |
| Wholesale Delivery Redirect | optional | Pending |
| Free Placement | optional | Pending |
| Cafe Register Categories | optional | Pending |
| Cafe Customer Control | optional | Pending |
| Complete Mod Pack | optional | Pending; stable components only |

Preserve existing folder names, binaries, tags, configuration and build workflows. Manager is the shared settings interface; do not introduce hard gameplay dependencies where none exist. Document settings requirements separately. Do not promote existing experimental builds without explicit live-test approval.

## Publishing setup

1. Create or select the single Nexus page and seed each file with an approved stable ZIP. Record the v3 mod ID and independent file IDs from the advanced file view. Never invent IDs.
2. Store NEXUSMODS_API_KEY as a GitHub Actions secret, never in source or logs. Store IDs as repository variables or non-secret manifest entries.
3. Use https://github.com/Nexus-Mods/upload-action pinned to a verified compatible revision. Verify current MD5 upload compliance (required since 2026-12-01) before use. API docs: https://api-docs.nexusmods.com/.
4. Implement manual workflow_dispatch publishing only, selecting one component and an exact approved GitHub release asset. Validate ZIP, version, component, approval and non-prerelease status before any upload. Dry run by default; fail closed on missing IDs or credentials. No automatic publication on push or build.
5. Upload with the matching file ID and category, archive the previous version only when approved, and keep update_mod_version false for optional components. Use a separate deliberate suite version policy. Prefix page changelog entries with component name; avoid duplicate append on retries.
6. Verify returned version ID and public file listing; record the result in release notes. Never claim success on an unverified response.

The official action updates existing files. The v3 API can also create new files and append changelogs; several endpoints remain experimental. Initial page creation and page-description editing are not verified. No Nexus publishing workflow is enabled by this documentation commit.

## AI handoff

Future development must preserve independent builds and the existing manager provider API. Keep experimental artifacts on GitHub, update component changelogs and handoff notes, and request explicit user approval before stable Nexus publication. Do not upload proprietary game assets.
