import { http } from '../../../shared/api/http'
import type { UserResponse } from '../types/auth'

export interface AuthConfigResponse {
  federatedOnly: boolean
  remoteLoginUrl: string
  dashboardPath: string
}

export async function getAuthConfig(): Promise<AuthConfigResponse> {
  const { data } = await http.get<AuthConfigResponse>('/auth/config')
  return data
}

export async function exchangeFederatedToken(token: string): Promise<UserResponse> {
  const { data } = await http.post<UserResponse>('/auth/federated/exchange', { token })
  return data
}

export async function me(): Promise<UserResponse> {
  const { data } = await http.get<UserResponse>('/auth/me')
  return data
}

export async function logout(): Promise<void> {
  await http.post('/auth/logout')
}
