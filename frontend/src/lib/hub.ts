import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr';

export const ROOM_STATE_EVENT = 'roomState';

export function createGameConnection(getToken: () => string): HubConnection {
  return new HubConnectionBuilder()
    .withUrl('/hubs/game', { accessTokenFactory: getToken })
    .withAutomaticReconnect([0, 1000, 2000, 5000, 10000, 15000, 30000])
    .configureLogging(LogLevel.Warning)
    .build();
}

/**
 * SignalR wraps server errors as
 * "An unexpected error occurred invoking 'X' on the server. HubException: <message>".
 * Players only need the message.
 */
export function hubErrorMessage(error: unknown): string {
  const message = error instanceof Error ? error.message : String(error);
  const marker = 'HubException: ';
  const index = message.indexOf(marker);
  if (index >= 0) return message.slice(index + marker.length);
  if (/connection/i.test(message)) return 'Lost the connection to the server. Trying to reconnect…';
  return 'Something went wrong. Please try again.';
}
