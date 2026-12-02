import axios from 'axios'

import router from '../../app/router'
import { clearSessionMarker } from '../utils/sessionCookie'

const baseURL =
  import.meta.env.VITE_API_BASE_URL?.replace(/\/$/, '') ??
  '/api'

export const http = axios.create({
  baseURL,
  withCredentials: true,
  headers: {
    Accept: 'application/json',
  },
})

http.interceptors.response.use(
  (response) => response,
  async (error) => {
    const isUnauthorized = error.response?.status === 401
    const isFederatedCheck = error.config?.url
      ?.replace(/\?.*$/, '')
      .includes('/auth/federated')

    if (isUnauthorized && !isFederatedCheck) {
      clearSessionMarker()

      const remoteUrl = import.meta.env.VITE_LOGIN_CONTROL_URL
      if (remoteUrl) {
        window.location.replace(remoteUrl)
        return Promise.reject(error)
      }

      if (router.currentRoute.value.name !== 'login') {
        await router.replace({ name: 'login' })
      }
    }

    return Promise.reject(error)
  },
)
