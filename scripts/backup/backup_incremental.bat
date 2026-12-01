@echo off
setlocal enabledelayedexpansion

REM ============================================================================
REM INCREMENTAL / DELTA BACKUP SCRIPT - PostgreSQL cajadb
REM Exports recent receipts, payment transactions, and audit logs
REM ============================================================================

for /f "tokens=2 delims==" %%I in ('wmic os get localdatetime /value') do set datetime=%%I
set TIMESTAMP=%datetime:~0,4%-%datetime:~4,2%-%datetime:~6,2%_%datetime:~8,2%-%datetime:~10,2%-%datetime:~12,2%

set BACKUP_DIR=backups\incremental
if not exist "%BACKUP_DIR%" mkdir "%BACKUP_DIR%"

set BACKUP_FILE=%BACKUP_DIR%\cajadb_incremental_%TIMESTAMP%.sql

echo ========================================================================
echo STARTING INCREMENTAL BACKUP (RECENT TRANSACTIONS AND AUDIT LOGS)...
echo Timestamp: %TIMESTAMP%
echo ========================================================================

REM Export receipts, audit logs, and payment transactions from the last 24 hours
docker exec -t tecnm_caja_db psql -U postgres -d cajadb -c "COPY (SELECT * FROM receipts WHERE issued_at >= CURRENT_DATE - INTERVAL '1 day') TO STDOUT WITH CSV HEADER;" > "%BACKUP_DIR%\receipts_delta_%TIMESTAMP%.csv"

docker exec -t tecnm_caja_db psql -U postgres -d cajadb -c "COPY (SELECT * FROM audit_logs WHERE performed_at >= CURRENT_DATE - INTERVAL '1 day') TO STDOUT WITH CSV HEADER;" > "%BACKUP_DIR%\audit_logs_delta_%TIMESTAMP%.csv"

docker exec -t tecnm_caja_db psql -U postgres -d cajadb -c "COPY (SELECT * FROM payment_transactions WHERE transaction_date >= CURRENT_DATE - INTERVAL '1 day') TO STDOUT WITH CSV HEADER;" > "%BACKUP_DIR%\transactions_delta_%TIMESTAMP%.csv"

echo [OK] Receipts delta exported: %BACKUP_DIR%\receipts_delta_%TIMESTAMP%.csv
echo [OK] Audit logs delta exported: %BACKUP_DIR%\audit_logs_delta_%TIMESTAMP%.csv
echo [OK] Payment transactions delta exported: %BACKUP_DIR%\transactions_delta_%TIMESTAMP%.csv

echo ========================================================================
echo INCREMENTAL BACKUP COMPLETED SUCCESSFULLY
echo ========================================================================
