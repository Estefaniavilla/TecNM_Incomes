import { createRouter, createWebHistory } from 'vue-router'

import { authRoutes, authenticatedAuthRoutes, exchangeFederatedToken, getAuthConfig } from '../../modules/auth'
import { cajaRoutes } from '../../modules/caja'
import { catalogosRoutes } from '../../modules/catalogos'
import {
  clearSessionMarker,
  hasActiveSession,
} from '../../shared/utils/sessionCookie'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    ...authRoutes,
    {
      path: '/',
      component: () => import('../layouts/MainLayout.vue'),
      meta: { requiresAuth: true },
      children: [
        {
          path: '',
          alias: ['home', 'inicio'],
          name: 'home',
          component: () => import('../../modules/home/views/HomeView.vue'),
          meta: { requiresAuth: true },
        },
        ...cajaRoutes,
        ...catalogosRoutes,
        ...authenticatedAuthRoutes,
      ],
    },
  ],
  scrollBehavior(to, _from, savedPosition) {
    return savedPosition ?? (to.hash ? { el: to.hash, top: 24 } : { top: 0 })
  },
})

function extractFederatedToken(to: { query: Record<string, unknown>; hash: string }): string | null {
  const queryToken = to.query.token ?? to.query.jwt ?? to.query.access_token ?? to.query.session
  if (typeof queryToken === 'string' && queryToken.trim().length > 0) {
    return queryToken.trim()
  }

  if (to.hash && to.hash.includes('token=')) {
    const hashParams = new URLSearchParams(to.hash.replace(/^#/, ''))
    const hashToken = hashParams.get('token') ?? hashParams.get('access_token')
    if (hashToken && hashToken.trim().length > 0) {
      return hashToken.trim()
    }
  }

  return null
}

router.beforeEach(async (to) => {
  // 1. Capture incoming federated token from TecNM_LoginControl (e.g. /dashboard?token=...)
  const incomingToken = extractFederatedToken(to)
  if (incomingToken) {
    try {
      await exchangeFederatedToken(incomingToken)
      const cleanedQuery = { ...to.query }
      delete cleanedQuery.token
      delete cleanedQuery.jwt
      delete cleanedQuery.access_token
      delete cleanedQuery.session

      return {
        path: to.path === '/' || to.name === 'login' ? '/dashboard' : to.path,
        query: cleanedQuery,
        replace: true,
      }
    } catch {
      clearSessionMarker()
    }
  }

  const isAuthenticated = hasActiveSession()

  // 2. Authenticated users visiting federated redirect go directly to /dashboard
  if (to.name === 'login' && isAuthenticated) {
    return { path: '/dashboard' }
  }

  // 3. Unauthenticated users are delegated to TecNM_LoginControl
  if (to.matched.some((record) => record.meta.requiresAuth) && !isAuthenticated) {
    clearSessionMarker()

    const envRemoteUrl = import.meta.env.VITE_LOGIN_CONTROL_URL
    if (envRemoteUrl) {
      window.location.replace(envRemoteUrl)
      return false
    }

    try {
      const cfg = await getAuthConfig()
      if (cfg.remoteLoginUrl) {
        window.location.replace(cfg.remoteLoginUrl)
        return false
      }
    } catch {
      // Fallback to federated redirect view
    }

    return {
      name: 'login',
      query: { redirect: to.fullPath },
    }
  }

  return true
})

export default router
