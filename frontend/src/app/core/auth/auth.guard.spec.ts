import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { authGuard, ownerGuard } from './auth.guard';

describe('authGuard', () => {
  const runGuard = () =>
    TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient()] });
  });

  it('sin sesión manda al login', () => {
    const result = runGuard() as UrlTree;

    expect(TestBed.inject(Router).serializeUrl(result)).toBe('/panel/login');
  });

  it('con sesión deja entrar al panel', () => {
    sessionStorage.setItem(
      'agenda.session',
      JSON.stringify({
        accessToken: 'token-1',
        expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
        name: 'Ana',
        role: 'Owner',
      }),
    );

    expect(runGuard()).toBe(true);
  });
});

describe('ownerGuard', () => {
  const store = (role: string) =>
    sessionStorage.setItem(
      'agenda.session',
      JSON.stringify({
        accessToken: 'token-1',
        expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
        name: 'Ana',
        role,
      }),
    );
  const runGuard = () =>
    TestBed.runInInjectionContext(() =>
      ownerGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient()] });
  });

  it('deja entrar al dueño a la configuración', () => {
    store('Owner');

    expect(runGuard()).toBe(true);
  });

  it('al personal lo devuelve a la agenda (D-25)', () => {
    store('Staff');

    const result = runGuard() as UrlTree;

    expect(TestBed.inject(Router).serializeUrl(result)).toBe('/panel');
  });
});
