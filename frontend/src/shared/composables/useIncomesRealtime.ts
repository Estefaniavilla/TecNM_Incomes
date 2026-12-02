import * as signalR from '@microsoft/signalr'
import { ref } from 'vue'

export interface IncomesRealtimeEvent {
  type: string
  title: string
  message: string
  reference?: string | null
  amount?: number | null
  timestamp: string
}

let sharedConnection: signalR.HubConnection | null = null

export function useIncomesRealtime(onEvent?: (event: IncomesRealtimeEvent) => void) {
  const connected = ref(false)
  const lastEvent = ref<IncomesRealtimeEvent | null>(null)

  async function start(): Promise<void> {
    if (!sharedConnection) {
      sharedConnection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/incomes', { withCredentials: true })
        .withAutomaticReconnect()
        .build()

      sharedConnection.onreconnected(() => {
        connected.value = true
      })
      sharedConnection.onclose(() => {
        connected.value = false
      })
    }

    const handler = (payload: IncomesRealtimeEvent) => {
      lastEvent.value = payload
      onEvent?.(payload)
    }

    sharedConnection.off('IncomesNotification')
    sharedConnection.on('IncomesNotification', handler)

    if (sharedConnection.state === signalR.HubConnectionState.Disconnected) {
      try {
        await sharedConnection.start()
        connected.value = true
      } catch (err) {
        console.warn('SignalR connection pending:', err)
        connected.value = false
      }
    } else if (sharedConnection.state === signalR.HubConnectionState.Connected) {
      connected.value = true
    }
  }

  async function stop(): Promise<void> {
    if (sharedConnection && sharedConnection.state === signalR.HubConnectionState.Connected) {
      sharedConnection.off('IncomesNotification')
    }
  }

  return {
    connected,
    lastEvent,
    start,
    stop,
  }
}
