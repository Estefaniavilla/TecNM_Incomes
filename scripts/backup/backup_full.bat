@echo off
setlocal enabledelayedexpansion

REM ============================================================================
REM FULL BACKUP SCRIPT - PostgreSQL cajadb
REM Database Administration / Integrated Project TecNM Campus Monclova
REM ============================================================================

for /f "tokens=2 delims==" %%I in ('wmic os get localdatetime /value') do set datetime=%%I
set TIMESTAMP=%datetime:~0,4%-%datetime:~4,2%-%datetime:~6,2%_%datetime:~8,2%-%datetime:~10,2%-%datetime:~12,2%

set BACKUP_DIR=backups\full
if not exist "%BACKUP_DIR%" mkdir "%BACKUP_DIR%"

set BACKUP_FILE=%BACKUP_DIR%\cajadb_full_%TIMESTAMP%.dump
set BACKUP_SQL=%BACKUP_DIR%\cajadb_full_%TIMESTAMP%.sql

echo ========================================================================
echo STARTING FULL BACKUP OF cajadb...
echo Timestamp: %TIMESTAMP%
echo ========================================================================

REM 1. Native PostgreSQL compressed binary backup (recommended for fast pg_restore)
docker exec -t tecnm_caja_db pg_dump -U postgres -d cajadb -F c -b -v > "%BACKUP_FILE%"

if %ERRORLEVEL% equ 0 (
    echo [OK] Binary backup generated: %BACKUP_FILE%
) else (
    echo [ERROR] Failed to generate binary backup.
    exit /b %ERRORLEVEL%
)

REM 2. Plain SQL dump (for inspection and portability)
docker exec -t tecnm_caja_db pg_dump -U postgres -d cajadb --clean --if-exists > "%BACKUP_SQL%"
if %ERRORLEVEL% equ 0 (
    echo [OK] SQL dump generated: %BACKUP_SQL%
)

echo.
echo ========================================================================
echo FULL BACKUP COMPLETED SUCCESSFULLY
echo ========================================================================
