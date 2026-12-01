#!/bin/bash
# ============================================================================
# FULL BACKUP SCRIPT - PostgreSQL cajadb
# Database Administration / Integrated Project TecNM Campus Monclova
# ============================================================================

set -e

TIMESTAMP=$(date +"%Y-%m-%d_%H-%M-%S")
BACKUP_DIR="backups/full"
mkdir -p "$BACKUP_DIR"

BACKUP_FILE="$BACKUP_DIR/cajadb_full_${TIMESTAMP}.dump"
BACKUP_SQL="$BACKUP_DIR/cajadb_full_${TIMESTAMP}.sql"

echo "========================================================================"
echo "STARTING FULL BACKUP OF cajadb..."
echo "Timestamp: $TIMESTAMP"
echo "========================================================================"

# 1. Compressed binary backup
docker exec -t tecnm_caja_db pg_dump -U postgres -d cajadb -F c -b -v > "$BACKUP_FILE"
echo "[OK] Binary backup generated: $BACKUP_FILE"

# 2. Plain SQL dump
docker exec -t tecnm_caja_db pg_dump -U postgres -d cajadb --clean --if-exists > "$BACKUP_SQL"
echo "[OK] SQL dump generated: $BACKUP_SQL"

echo "========================================================================"
echo "FULL BACKUP COMPLETED SUCCESSFULLY"
echo "========================================================================"
