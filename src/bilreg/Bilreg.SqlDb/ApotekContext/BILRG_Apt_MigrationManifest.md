# Apotek Queue — Migration Manifest

**Audience:** DBA / integration ops  
**Authority:** `Bilreg.Application.ApotekContext.QueueFeature.ApotekQueueMigrationManifest`  
**Scripts root:** `src/bilreg/Bilreg.SqlDb/ApotekContext/`

## Apply order (greenfield / disposable)

| # | Relative path | Guard (skip if table exists) |
|---|---------------|------------------------------|
| 1 | `BILRG_AptConfig.sql` | `BILRG_AptConfig` |
| 2 | `BILRG_AptServicePoint.sql` | `BILRG_AptServicePoint` |
| 3 | `BILRG_AptLoketCurrentCall.sql` | `BILRG_AptLoketCurrentCall` |
| 4 | `BILRG_AptQueueEntry.sql` | `BILRG_AptQueueEntry` |
| 5 | `BILRG_AptQueueMapping.sql` | `BILRG_AptQueueMapping` |
| 6 | `BILRG_AptServicePoint_Alter_LayananId.sql` | — (idempotent alter: rename DepoFarmasiId → LayananId) |
| 7 | `BILRG_AptLoketCurrentCall_Alter_LayananId.sql` | — (idempotent alter: rename DepoFarmasiId → LayananId) |

>Greenfield `CREATE TABLE` scripts are not wrapped `IF NOT EXISTS`. Prefer a fresh empty database for first apply. The alter scripts use `IF OBJECT_ID(...) IS NOT NULL` guards and are safe to run on any database state.

## Required indexes (preflight)

| Index | Table |
|-------|-------|
| `IX_BILRG_AptServicePoint_Layanan` | `BILRG_AptServicePoint` |
| `IX_BILRG_AptLoketCurrentCall_Layanan_Type` | `BILRG_AptLoketCurrentCall` |

## Seed

After migrate, apply an approved Service Point seed (example only):

`BILRG_Apt_Seed_ServicePoints_Jaminan.sql`

Do not use example IDs/prefixes in production without Ops approval.

## Rollback boundary

| Environment | Action |
|-------------|--------|
| Disposable / integration (no retained data) | `BILRG_Apt_Rollback.sql` |
| Brownfield / production with data | Disable `PharmacyQueueApi` feature flags + redeploy previous binary; **do not** DROP TABLE |

Rollback drops **additive Apotek tables only**. It does **not** drop physician/legacy tables.

## Related

- Phase 1 verification: `docs/contexts/pasien-tracker/tracker-admission-queue-phase1-verification-report.md`
- Runbook: `docs/contexts/pasien-tracker/TRACKER-ADMISSION-QUEUE-RUNBOOK.md`