<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { getAuthConfig } from '../api/authApi'

const remoteUrl = ref(import.meta.env.VITE_LOGIN_CONTROL_URL || '')
const checking = ref(true)
const errorMsg = ref('')

onMounted(async () => {
  try {
    if (!remoteUrl.value) {
      const cfg = await getAuthConfig()
      remoteUrl.value = cfg.remoteLoginUrl || ''
    }

    if (remoteUrl.value) {
      window.location.replace(remoteUrl.value)
      return
    }
  } catch {
    errorMsg.value = 'No se pudo consultar la configuración de TecNM_LoginControl.'
  } finally {
    checking.value = false
  }
})
</script>

<template>
  <main class="federated-page">
    <section class="federated-card">
      <div class="badge">Identidad Federada · TecNM</div>
      <h1>Acceso delegado a TecNM_LoginControl</h1>
      <p v-if="checking">Verificando sesión institucional y redirigiendo al portal central...</p>
      <p v-else>
        Este módulo no utiliza inicio de sesión local. Todas las sesiones deben autenticarse a
        través del componente central <strong>TecNM_LoginControl</strong>.
      </p>

      <div v-if="!checking" class="info-box">
        <p><strong>URL de retorno configurada:</strong> <code>/dashboard</code></p>
        <p v-if="remoteUrl">
          <a class="btn-redirect" :href="remoteUrl">Ir a TecNM_LoginControl</a>
        </p>
        <p v-else class="hint">
          En espera de conexión desde <code>TecNM_LoginControl</code> (o configura
          <code>VITE_LOGIN_CONTROL_URL</code> para redirección automática).
        </p>
        <p v-if="errorMsg" class="error">{{ errorMsg }}</p>
      </div>
    </section>
  </main>
</template>

<style scoped>
.federated-page {
  min-height: 100vh;
  display: grid;
  place-items: center;
  padding: 24px;
  background: linear-gradient(135deg, #0f294a 0%, #1b396a 100%);
  color: #1e293b;
}
.federated-card {
  width: min(560px, 100%);
  background: #ffffff;
  border-radius: 14px;
  padding: 32px;
  box-shadow: 0 20px 45px rgba(15, 23, 42, 0.25);
}
.badge {
  display: inline-block;
  font-size: 12px;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.06em;
  color: #1b396a;
  background: #e0ecff;
  padding: 4px 10px;
  border-radius: 999px;
  margin-bottom: 12px;
}
h1 {
  margin: 0 0 12px;
  font-size: 22px;
  color: #0f294a;
}
p {
  margin: 0 0 12px;
  line-height: 1.55;
  color: #334155;
}
.info-box {
  margin-top: 16px;
  padding: 16px;
  border-radius: 10px;
  background: #f8fafc;
  border: 1px solid #e2e8f0;
}
.btn-redirect {
  display: inline-block;
  margin-top: 8px;
  padding: 10px 18px;
  border-radius: 8px;
  background: #1b396a;
  color: #ffffff;
  font-weight: 600;
  text-decoration: none;
}
.hint {
  font-size: 13px;
  color: #475569;
  margin-bottom: 0;
}
.error {
  color: #b91c1c;
  font-size: 13px;
  margin-top: 8px;
}
</style>
