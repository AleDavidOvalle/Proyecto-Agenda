import { DestroyRef, inject, Injectable, InjectionToken, signal } from '@angular/core';
import { HubConnectionBuilder } from '@microsoft/signalr';
import { AuthSession } from '../auth/auth-session';

export type LiveStatus = 'connecting' | 'live' | 'reconnecting' | 'offline';

export interface AgendaLiveHandlers {
  /** La agenda de ese día ("2026-12-10") cambió (D-13). */
  agendaChanged(date: string): void;
  /** La conexión volvió después de caerse: pudo perderse algún aviso mientras tanto. */
  reconnected(): void;
}

/** Crea el constructor de la conexión. Es un token para que las pruebas puedan cambiarlo por uno falso. */
export const HUB_CONNECTION_BUILDER = new InjectionToken<() => HubConnectionBuilder>(
  'HUB_CONNECTION_BUILDER',
  {
    factory: () => () => new HubConnectionBuilder(),
  },
);

/**
 * La conexión del panel con el hub de SignalR. Vive lo mismo que la página que la usa: al salir de la página, la
 * conexión se cierra.
 */
@Injectable()
export class AgendaLive {
  private readonly session = inject(AuthSession);
  private readonly createBuilder = inject(HUB_CONNECTION_BUILDER);
  private stop?: () => Promise<void>;

  readonly status = signal<LiveStatus>('connecting');

  constructor() {
    inject(DestroyRef).onDestroy(() => void this.stop?.());
  }

  connect(handlers: AgendaLiveHandlers): void {
    const connection = this.createBuilder()
      .withUrl('/hubs/agenda', {
        // SignalR pide el token en cada conexión y reconexión; en un WebSocket lo manda en la URL.
        accessTokenFactory: () => this.session.token() ?? '',
      })
      .withAutomaticReconnect() // Reintenta a los 0, 2, 10 y 30 segundos; después se rinde.
      .build();

    connection.on('AgendaChanged', (date: string) => handlers.agendaChanged(date));
    connection.onreconnecting(() => this.status.set('reconnecting'));
    connection.onreconnected(() => {
      this.status.set('live');
      handlers.reconnected();
    });
    connection.onclose(() => this.status.set('offline'));

    this.stop = () => connection.stop();
    connection.start().then(
      () => this.status.set('live'),
      () => this.status.set('offline'),
    );
  }
}
