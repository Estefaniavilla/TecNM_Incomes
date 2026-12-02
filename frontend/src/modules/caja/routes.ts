import type { RouteRecordRaw } from 'vue-router'

export const cajaRoutes: RouteRecordRaw[] = [
  {
    path: 'cashier/receipt',
    alias: ['caja/recibo'],
    name: 'caja-recibo',
    component: () => import('./views/CajaPrincipalView.vue'),
    meta: { requiresAuth: true },
  },
  {
    path: 'cashier/indicators',
    alias: ['dashboard', 'caja/indicadores', 'cashier/dashboard'],
    name: 'caja-indicadores',
    component: () => import('./views/DashboardIndicadoresView.vue'),
    meta: { requiresAuth: true },
  },
]

