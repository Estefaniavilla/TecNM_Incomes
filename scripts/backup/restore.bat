@echo off
setlocal enabledelayedexpansion

REM ============================================================================
REM DATABASE RESTORE / DISASTER RECOVERY SCRIPT - PostgreSQL cajadb
REM Usage: restore.bat [path_to_dump_or_sql_file]
REM ============================================================================

set BACKUP_FILE=%1

if "%BACKUP_FILE%"=="" (
    echo [ERROR] Please specify the backup file path.
    echo Example: scripts\backup\restore.bat backups\full\cajadb_full_2026-11-27_09-00-00.dump
    echo Or SQL file: scripts\backup\restore.bat backups\full\cajadb_full_2026-11-27_09-00-00.sql
    exit /b 1
)

if not exist "%BACKUP_FILE%" (
    echo [ERROR] Backup file does not exist: %BACKUP_FILE%
    exit /b 1
)

echo ========================================================================
echo STARTING DATABASE RESTORE FOR cajadb...
echo File: %BACKUP_FILE%
echo ========================================================================

REM Check whether file is binary dump or plain SQL script
if "%BACKUP_FILE:~-5%"==".dump" (
    echo [INFO] Restoring binary archive via pg_restore...
    type "%BACKUP_FILE%" | docker exec -i tecnm_caja_db pg_restore -U postgres -d cajadb --clean --if-exists -v
) else (
    echo [INFO] Restoring SQL script via psql...
    type "%BACKUP_FILE%" | docker exec -i tecnm_caja_db psql -U postgres -d cajadb
)

if %ERRORLEVEL% equ 0 (
    echo [OK] Database restored successfully.
) else (
    echo [WARNING] Restore exited with code %ERRORLEVEL% (check standard pg_restore warnings if objects pre-existed).
)

echo ========================================================================
echo RESTORE PROCESS COMPLETED
echo ========================================================================
