import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { RecoverPasswordPage } from './recover-password-page';
import { ResetPasswordPage } from './reset-password-page';

describe('Recuperar la contraseña (D-29)', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<unknown>;

  const element = () => fixture.nativeElement as HTMLElement;

  async function open(page: Type<unknown>, query: Record<string, string> = {}) {
    TestBed.configureTestingModule({
      imports: [page],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    // Solo los parámetros del link: el resto de la ruta la siguen usando los routerLink.
    const route = TestBed.inject(ActivatedRoute);
    vi.spyOn(route.snapshot, 'queryParamMap', 'get').mockReturnValue(convertToParamMap(query));
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(page);
    await fixture.whenStable();
  }

  async function submit(field: string, value: string) {
    const input = element().querySelector<HTMLInputElement>(`input[formcontrolname="${field}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    element().querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await Promise.resolve();
  }

  afterEach(() => http.verify());

  it('pide el link y no dice si el correo tiene cuenta', async () => {
    await open(RecoverPasswordPage);
    await submit('email', 'ana@barberia.com');

    const request = http.expectOne('/api/auth/password-reset-request');
    expect(request.request.body).toEqual({ email: 'ana@barberia.com' });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(element().textContent).toContain('Revisa tu correo');
    expect(element().querySelector('[role="status"]')?.textContent).toContain(
      'Si ana@barberia.com es de un usuario del panel',
    );
  });

  it('con un correo mal escrito no envía nada', async () => {
    await open(RecoverPasswordPage);
    await submit('email', 'no-es-correo');
  });

  it('cambia la contraseña con el código del link y lleva al login', async () => {
    await open(ResetPasswordPage, { codigo: 'abc-_1' });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await submit('password', 'corta12'); // Muy corta: no se envía.
    await submit('password', 'nueva-clave-1');

    const request = http.expectOne('/api/auth/password-reset');
    expect(request.request.body).toEqual({ code: 'abc-_1', newPassword: 'nueva-clave-1' });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/panel/login'], { queryParams: { clave: 'nueva' } });
  });

  it('si el link venció o ya se usó, ofrece pedir otro', async () => {
    await open(ResetPasswordPage, { codigo: 'abc' });
    await submit('password', 'nueva-clave-1');
    const title = 'Este link ya no sirve: venció o ya se usó. Pide uno nuevo.';
    http
      .expectOne('/api/auth/password-reset')
      .flush({ title }, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(element().querySelector('[role="alert"]')?.textContent).toContain(title);
    expect(element().querySelector('a')?.getAttribute('href')).toBe('/panel/recuperar');
    expect(element().querySelector('form')).toBeNull();
  });

  it('sin código en el link no muestra el formulario', async () => {
    await open(ResetPasswordPage);

    expect(element().querySelector('form')).toBeNull();
    expect(element().textContent).toContain('El link está incompleto');
  });
});
