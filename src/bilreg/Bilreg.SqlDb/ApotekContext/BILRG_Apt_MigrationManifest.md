# Apotek Queue — Migration Manifest

**Audience:** DBA / integration ops  
**Authority:** `Bilreg.Application.ApotekContext.QueueFeature.ApotekQueueMigrationManifest`  
**Scripts root:** `src/bilreg/Bilreg.SqlDb/ApotekContext/`

## Apply order (greenfield / disposable)

| # | Relative path | Guard (skip if table exists) |
|---|---|---|
| 1 | `BILRG_AptConfig.sql` | `BILRG_AptConfig` |
| 2 | `BILRG_AptConfigLocal.sql` | `BILRG_AptConfigLocal` |
| 3 | `BILRG_AptServicePoint.sql` | `BILRG_AptServicePoint` |
| 4 | `BILRG_AptWorkstation.sql` | `BILRG_AptWorkstation` |
| 5 | `BILRG_AptWorkstationCall.sql` | `BILRG_AptWorkstationCall` |
| 6 | `BILRG_AptServicePointWorkstation.sql` | `BILRG_AptServicePointWorkstation` |
| 7 | `BILRG_AptQueueEntry.sql` | `BILRG_AptQueueEntry` |
| 8 | `BILRG_AptQueueMapping.sql` | `BILRG_AptQueueMapping` |
| 9 | `BILRG_AptQueueClose.sql` | `BILRG_AptQueueClose` |
| 10 | `BILRG_AptServicePoint_Alter_LayananId.sql` | — (idempotent alter: rename DepoFarmasiId → LayananId) |
| 11 | `BILRG_Apt_Migrate_I0353_Workstation.sql` | — (idempotent I0353 migration: Stage/Scope + Workstation + drop Loket tables) |

> Greenfield `CREATE TABLE` scripts are not wrapped `IF NOT EXISTS`. Prefer a fresh empty database for first apply. For brownfield upgrades from `Loket` schema, run `BILRG_Apt_Migrate_I0353_Workstation.sql` before deploying the updated `b09-bilreg-api` binary.

## Required indexes (preflight)

| Index | Table |
|-------|-------|
| `IX_BILRG_AptServicePoint_Layanan` | `BILRG_AptServicePoint` |
| `IX_BILRG_AptServicePoint_LayananStage` | `BILRG_AptServicePoint` |
| `IX_BILRG_AptWorkstation_Layanan_Type` | `BILRG_AptWorkstation` |
| `IX_BILRG_AptWorkstationCall_Queue` | `BILRG_AptWorkstationCall` |
| `IX_BILRG_AptWorkstationCall_ServicePoint_Active` | `BILRG_AptWorkstationCall` |
| `IX_BILRG_AptServicePointWorkstation_Workstation` | `BILRG_AptServicePointWorkstation` |

## Seed

After migrate, apply an approved Service Point & Workstation seed (example only):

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
