import type { RouteRecordRaw } from 'vue-router'

export const authRoutes: RouteRecordRaw[] = [
  {
    path: '/federated-auth',
    alias: ['/login'],
    name: 'login',
    component: () => import('./views/FederatedRedirectView.vue'),
  },
]

export const authenticatedAuthRoutes: RouteRecordRaw[] = [
  {
    path: 'session',
    alias: ['sesion'],
    name: 'session',
    component: () => import('./views/SessionView.vue'),
    meta: { requiresAuth: true },
  },
]
