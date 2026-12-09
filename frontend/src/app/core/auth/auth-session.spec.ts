import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthSession, LoginResult } from './auth-session';

const inHours = (hours: number) => new Date(Date.now() + hours * 3_600_000).toISOString();

describe('AuthSession', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('al iniciar sesión guarda el token en sessionStorage (D-12)', async () => {
    const session = TestBed.inject(AuthSession);

    const login = session.login('admin@barberia.com', 'Agenda2026!');
    const request = http.expectOne('/api/auth/login');
    expect(request.request.body).toEqual({ email: 'admin@barberia.com', password: 'Agenda2026!' });
    request.flush({
      accessToken: 'token-1',
      expiresAt: inHours(8),
      name: 'Administrador',
    } satisfies LoginResult);
    await login;

    expect(session.token()).toBe('token-1');
    expect(session.userName()).toBe('Administrador');
    expect(sessionStorage.getItem('agenda.session')).toContain('token-1');
  });

  it('sigue con la sesión después de recargar la página', () => {
    sessionStorage.setItem(
      'agenda.session',
      JSON.stringify({ accessToken: 'token-1', expiresAt: inHours(1), name: 'Ana' }),
    );

    // Un servicio nuevo es lo mismo que abrir la aplicación otra vez.
    expect(TestBed.inject(AuthSession).isAuthenticated()).toBe(true);
  });

  it('un token vencido no cuenta como sesión, y se borra', () => {
    sessionStorage.setItem(
      'agenda.session',
      JSON.stringify({ accessToken: 'token-1', expiresAt: inHours(-1), name: 'Ana' }),
    );
    const session = TestBed.inject(AuthSession);

    expect(session.isAuthenticated()).toBe(false);
    expect(sessionStorage.getItem('agenda.session')).toBeNull();
  });

  it('un valor dañado en sessionStorage equivale a no tener sesión', () => {
    sessionStorage.setItem('agenda.session', '{no es json');

    expect(TestBed.inject(AuthSession).isAuthenticated()).toBe(false);
  });

  it('cerrar sesión borra el token', () => {
    sessionStorage.setItem(
      'agenda.session',
      JSON.stringify({ accessToken: 'token-1', expiresAt: inHours(1), name: 'Ana' }),
    );
    const session = TestBed.inject(AuthSession);

    session.logout();

    expect(session.token()).toBeNull();
    expect(sessionStorage.getItem('agenda.session')).toBeNull();
  });
});
