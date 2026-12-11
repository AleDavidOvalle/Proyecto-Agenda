import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { AgendaLive, HUB_CONNECTION_BUILDER } from './agenda-live';

/** Una conexión falsa que guarda los handlers para poder dispararlos desde la prueba. */
class FakeConnection {
  handlers = new Map<string, (...args: unknown[]) => void>();
  reconnecting?: () => void;
  reconnected?: () => void;
  closed?: () => void;
  start = vi.fn(() => Promise.resolve());
  stop = vi.fn(() => Promise.resolve());
  on(event: string, handler: (...args: unknown[]) => void) {
    this.handlers.set(event, handler);
  }
  onreconnecting(handler: () => void) {
    this.reconnecting = handler;
  }
  onreconnected(handler: () => void) {
    this.reconnected = handler;
  }
  onclose(handler: () => void) {
    this.closed = handler;
  }
}

describe('AgendaLive', () => {
  let connection: FakeConnection;
  let url: string;
  let tokenFactory: () => string;

  beforeEach(() => {
    sessionStorage.setItem(
      'agenda.session',
      JSON.stringify({
        accessToken: 'token-1',
        expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
        name: 'Ana',
        role: 'Staff',
      }),
    );
    connection = new FakeConnection();
    const builder = {
      withUrl(u: string, options: { accessTokenFactory: () => string }) {
        url = u;
        tokenFactory = options.accessTokenFactory;
        return builder;
      },
      withAutomaticReconnect: () => builder,
      build: () => connection,
    };
    TestBed.configureTestingModule({
      providers: [
        AgendaLive,
        provideHttpClient(),
        { provide: HUB_CONNECTION_BUILDER, useValue: () => builder },
      ],
    });
  });

  afterEach(() => sessionStorage.clear());

  const handlers = { agendaChanged: vi.fn(), reconnected: vi.fn() };

  it('se conecta al hub con el token del panel y pasa los avisos', async () => {
    const live = TestBed.inject(AgendaLive);

    live.connect(handlers);
    await Promise.resolve(); // Deja que termine start().

    expect(url).toBe('/hubs/agenda');
    expect(tokenFactory()).toBe('token-1');
    expect(live.status()).toBe('live');

    connection.handlers.get('AgendaChanged')!('2026-12-10');
    expect(handlers.agendaChanged).toHaveBeenCalledWith('2026-12-10');
  });

  it('muestra cuándo se cae y cuándo vuelve, y al volver pide recargar', () => {
    const live = TestBed.inject(AgendaLive);
    live.connect(handlers);

    connection.reconnecting!();
    expect(live.status()).toBe('reconnecting');

    connection.reconnected!();
    expect(live.status()).toBe('live');
    expect(handlers.reconnected).toHaveBeenCalled();

    connection.closed!();
    expect(live.status()).toBe('offline');
  });

  it('si no se puede conectar, queda sin conexión en vivo', async () => {
    connection.start.mockReturnValueOnce(Promise.reject(new Error('401')));
    const live = TestBed.inject(AgendaLive);

    live.connect(handlers);
    await Promise.resolve();
    await Promise.resolve();

    expect(live.status()).toBe('offline');
  });

  it('cierra la conexión al salir de la página', () => {
    TestBed.inject(AgendaLive).connect(handlers);

    TestBed.resetTestingModule(); // Destruye lo que creó TestBed, como cuando se sale de la página.

    expect(connection.stop).toHaveBeenCalled();
  });
});
