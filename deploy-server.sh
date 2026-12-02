#!/usr/bin/env bash
set -euo pipefail

# ==============================================================================
# Script de despliegue para servidor Linux (Debian 13) vía SSH / PuTTY
# Proyecto: TecNM_Incomes
# ==============================================================================

REPO_URL="https://github.com/RubenTecNM/TecNM_Incomes.git"
API_KEY_DEFAULT="tecnm_incomes_live_key_9f8a7b6c5d4e3f2a1b0c9d8e7f6a5b4c3d2e1f0a9b8c7d6e"

echo "============================================================"
echo "  Despliegue de TecNM_Incomes en Servidor (Debian / Docker)   "
echo "============================================================"

# 1. Validar herramientas necesarias
for cmd in git docker; do
  if ! command -v "$cmd" >/dev/null 2>&1; then
    echo "[ERROR] '$cmd' no está instalado en este servidor."
    echo "Instálalo primero y vuelve a ejecutar este script."
    exit 1
  fi
done

if ! docker compose version >/dev/null 2>&1; then
  echo "[ERROR] 'docker compose' (plugin v2) no está disponible."
  exit 1
fi

# 2. Clonar o actualizar repositorio si no estamos dentro de él
if [ ! -f "docker-compose.yml" ]; then
  if [ -d "TecNM_Incomes" ]; then
    cd TecNM_Incomes
  else
    echo "[1/5] Clonando repositorio..."
    git clone "$REPO_URL"
    cd TecNM_Incomes
  fi
else
  echo "[1/5] Repositorio detectado en $(pwd). Actualizando..."
  git pull --ff-only origin main || true
fi

# 3. Detectar IP del servidor para sugerirla por defecto
DETECTED_IP="$(hostname -I 2>/dev/null | awk '{print $1}' || echo 'localhost')"
[ -z "$DETECTED_IP" ] && DETECTED_IP="localhost"

echo ""
echo "[2/5] Configuración de red y Login Federado (TecNM_LoginControl)"
read -r -p "IP o dominio de este servidor [$DETECTED_IP]: " SERVER_HOST
SERVER_HOST="${SERVER_HOST:-$DETECTED_IP}"

read -r -p "URL del Login Remoto de TecNM_LoginControl (Enter si aún no la tienes): " REMOTE_LOGIN_URL
read -r -p "URL de validación remota de TecNM_LoginControl (Enter si es JWT compartido): " VALIDATE_URL

FRONTEND_ORIGIN="http://${SERVER_HOST}:6030"
DASHBOARD_URL="${FRONTEND_ORIGIN}/dashboard"
BACKEND_URL="http://${SERVER_HOST}:6040"

# 4. Crear backend/.env desde .env.example si no existe o actualizar variables
echo "[3/5] Configurando backend/.env y docker-compose.override.yml..."
if [ -f "backend/.env.example" ] && [ ! -f "backend/.env" ]; then
  cp backend/.env.example backend/.env
fi

cat > docker-compose.override.yml <<EOF
services:
  backend:
    environment:
      - Cors__AllowedOrigin=${FRONTEND_ORIGIN}
      - LoginControl__ApiKey=${API_KEY_DEFAULT}
      - LoginControl__DashboardPath=/dashboard
      - LoginControl__RemoteLoginUrl=${REMOTE_LOGIN_URL}
      - LoginControl__ValidateUrl=${VALIDATE_URL}
  frontend:
    environment:
      - VITE_BACKEND_URL=http://backend:8080
      - VITE_LOGIN_CONTROL_URL=${REMOTE_LOGIN_URL}
EOF

# 5. Construir y levantar contenedores
echo "[4/5] Compilando y levantando contenedores Docker..."
docker compose up -d --build

echo "[5/5] Esperando unos segundos a que inicie el backend..."
sleep 6
docker compose ps

echo ""
echo "============================================================"
echo "  DESPLIEGUE LISTO PARA PRUEBAS CON TecNM_LoginControl      "
echo "============================================================"
echo "  Dashboard URL (para el profe): ${DASHBOARD_URL}"
echo "  API Key (para el profe):       ${API_KEY_DEFAULT}"
echo "  Handshake Endpoint:            ${BACKEND_URL}/api/auth/federated/handshake"
echo "  Swagger OpenAPI:               ${BACKEND_URL}/swagger"
echo "  Health Check:                  ${BACKEND_URL}/api/health"
echo "============================================================"
