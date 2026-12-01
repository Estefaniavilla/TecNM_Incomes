#!/bin/bash
# ============================================================================
# INCREMENTAL / DELTA BACKUP SCRIPT - PostgreSQL cajadb
# Exports recent receipts, payment transactions, and audit logs
# ============================================================================

set -e

TIMESTAMP=$(date +"%Y-%m-%d_%H-%M-%S")
BACKUP_DIR="backups/incremental"
mkdir -p "$BACKUP_DIR"

echo "========================================================================"
echo "STARTING INCREMENTAL BACKUP (RECENT TRANSACTIONS AND AUDIT LOGS)..."
echo "Timestamp: $TIMESTAMP"
echo "========================================================================"

docker exec -t tecnm_caja_db psql -U postgres -d cajadb -c "COPY (SELECT * FROM receipts WHERE issued_at >= CURRENT_DATE - INTERVAL '1 day') TO STDOUT WITH CSV HEADER;" > "$BACKUP_DIR/receipts_delta_${TIMESTAMP}.csv"
docker exec -t tecnm_caja_db psql -U postgres -d cajadb -c "COPY (SELECT * FROM audit_logs WHERE performed_at >= CURRENT_DATE - INTERVAL '1 day') TO STDOUT WITH CSV HEADER;" > "$BACKUP_DIR/audit_logs_delta_${TIMESTAMP}.csv"
docker exec -t tecnm_caja_db psql -U postgres -d cajadb -c "COPY (SELECT * FROM payment_transactions WHERE transaction_date >= CURRENT_DATE - INTERVAL '1 day') TO STDOUT WITH CSV HEADER;" > "$BACKUP_DIR/transactions_delta_${TIMESTAMP}.csv"

echo "[OK] Receipts delta exported: $BACKUP_DIR/receipts_delta_${TIMESTAMP}.csv"
echo "[OK] Audit logs delta exported: $BACKUP_DIR/audit_logs_delta_${TIMESTAMP}.csv"
echo "[OK] Payment transactions delta exported: $BACKUP_DIR/transactions_delta_${TIMESTAMP}.csv"

echo "========================================================================"
echo "INCREMENTAL BACKUP COMPLETED SUCCESSFULLY"
echo "========================================================================"
