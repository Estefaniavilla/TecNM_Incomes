import type { RouteRecordRaw } from 'vue-router'

export const catalogosRoutes: RouteRecordRaw[] = [
  {
    path: 'catalogs/employees',
    alias: ['catalogos/empleados'],
    name: 'catalogos-empleados',
    component: () => import('./views/EmpleadosView.vue'),
    meta: { requiresAuth: true },
  },
  {
    path: 'catalogs/accounts',
    alias: ['catalogos/cuentas'],
    name: 'catalogos-cuentas',
    component: () => import('./views/CuentasView.vue'),
    meta: { requiresAuth: true },
  },
  {
    path: 'catalogs/concepts',
    alias: ['catalogos/conceptos'],
    name: 'catalogos-conceptos',
    component: () => import('./views/ConceptosView.vue'),
    meta: { requiresAuth: true },
  },
]

