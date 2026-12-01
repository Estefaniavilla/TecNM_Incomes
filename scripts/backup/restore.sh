#!/bin/bash
# ============================================================================
# DATABASE RESTORE / DISASTER RECOVERY SCRIPT - PostgreSQL cajadb
# ============================================================================

set -e

BACKUP_FILE="$1"

if [ -z "$BACKUP_FILE" ]; then
    echo "[ERROR] Please specify the backup file path."
    echo "Example: ./scripts/backup/restore.sh backups/full/cajadb_full_2026-11-27_09-00-00.dump"
    exit 1
fi

if [ ! -f "$BACKUP_FILE" ]; then
    echo "[ERROR] Backup file does not exist: $BACKUP_FILE"
    exit 1
fi

echo "========================================================================"
echo "STARTING DATABASE RESTORE FOR cajadb..."
echo "File: $BACKUP_FILE"
echo "========================================================================"

if [[ "$BACKUP_FILE" == *.dump ]]; then
    echo "[INFO] Restoring binary archive via pg_restore..."
    docker exec -i tecnm_caja_db pg_restore -U postgres -d cajadb --clean --if-exists -v < "$BACKUP_FILE"
else
    echo "[INFO] Restoring SQL script via psql..."
    docker exec -i tecnm_caja_db psql -U postgres -d cajadb < "$BACKUP_FILE"
fi

echo "========================================================================"
echo "RESTORE PROCESS COMPLETED"
echo "========================================================================"
