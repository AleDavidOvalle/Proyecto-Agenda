import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthSession } from './auth-session';
import { authInterceptor } from './auth.interceptor';

describe('authInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;
  let router: Router;

  function signIn(): void {
    sessionStorage.setItem(
      'agenda.session',
      JSON.stringify({
        accessToken: 'token-1',
        expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
        name: 'Ana',
        role: 'Owner',
      }),
    );
  }

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(true);
  });

  function setUp(): void {
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  }

  afterEach(() => backend.verify());

  it('agrega el token a las peticiones del panel', () => {
    signIn();
    setUp();

    http.get('/api/panel/agenda').subscribe();

    expect(backend.expectOne('/api/panel/agenda').request.headers.get('Authorization')).toBe(
      'Bearer token-1',
    );
  });

  it('no manda el token a la API pública, aunque haya sesión', () => {
    signIn();
    setUp();

    http.get('/api/services').subscribe();

    expect(backend.expectOne('/api/services').request.headers.has('Authorization')).toBe(false);
  });

  it('si la API responde 401, cierra la sesión y lleva al login', async () => {
    signIn();
    setUp();

    const request = firstValueFrom(http.get('/api/panel/agenda'));
    backend.expectOne('/api/panel/agenda').flush(null, { status: 401, statusText: 'Unauthorized' });

    await expect(request).rejects.toMatchObject({ status: 401 });
    expect(TestBed.inject(AuthSession).isAuthenticated()).toBe(false);
    expect(router.navigate).toHaveBeenCalledWith(['/panel/login'], {
      queryParams: { sesion: 'vencida' },
    });
  });

  it('un 401 de una petición con el token anterior no cierra la sesión nueva (D-28)', async () => {
    signIn();
    setUp();
    const session = TestBed.inject(AuthSession);

    const late = firstValueFrom(http.get('/api/panel/agenda'));
    const change = session.changePassword('Secreta123!', 'nueva-clave-1');
    backend.expectOne('/api/panel/account/password').flush({
      accessToken: 'token-2',
      expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
      name: 'Ana',
      role: 'Owner',
    });
    await change;
    backend.expectOne('/api/panel/agenda').flush(null, { status: 401, statusText: 'Unauthorized' });

    await expect(late).rejects.toMatchObject({ status: 401 });
    expect(session.token()).toBe('token-2');
    expect(router.navigate).not.toHaveBeenCalled();
  });
});
