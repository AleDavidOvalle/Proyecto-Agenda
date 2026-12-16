import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import { AdminUser } from '../core/api-models';
import { UsersPage } from './users-page';

const users = (): AdminUser[] => [
  {
    id: 'u1',
    name: 'Administrador',
    email: 'admin@barberia.com',
    role: 'Owner',
    isActive: true,
    isYou: true,
    version: 'v1',
  },
  {
    id: 'u2',
    name: 'Recepción',
    email: 'recepcion@barberia.com',
    role: 'Staff',
    isActive: false,
    isYou: false,
    version: 'v2',
  },
];

describe('UsersPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<UsersPage>;
  let dialogResult: unknown;
  let notices: string[];

  const element = () => fixture.nativeElement as HTMLElement;
  const rows = () => [...element().querySelectorAll('.row:not(.head)')];

  // Después de guardar, la página vuelve a pedir la lista. No sirve whenStable: esperaría también esa petición.
  async function afterTheRequest() {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  beforeEach(async () => {
    notices = [];
    TestBed.configureTestingModule({
      imports: [UsersPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MatDialog, useValue: { open: () => ({ afterClosed: () => of(dialogResult) }) } },
        { provide: MatSnackBar, useValue: { open: (message: string) => notices.push(message) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(UsersPage);
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne('/api/panel/users').flush(users());
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  it('muestra a todos los usuarios con su correo, su rol y si pueden entrar', () => {
    const cell = (row: number, selector: string) =>
      rows()[row].querySelector(selector)?.textContent?.trim();
    expect(cell(0, '.you')).toBe('Tú');
    expect([cell(0, '.email'), cell(0, '.role')]).toEqual(['admin@barberia.com', 'Dueño']);
    expect([cell(1, '.email'), cell(1, '.role')]).toEqual(['recepcion@barberia.com', 'Personal']);
    expect(rows()[1].querySelector('.you')).toBeNull();
    expect(rows()[1].classList).toContain('inactive');
    expect(element().querySelector('.footnote')?.textContent).toContain('1 de 2');
  });

  it('no deja desactivarse a uno mismo', () => {
    const toggles = [...element().querySelectorAll<HTMLButtonElement>('mat-slide-toggle button')];
    expect(toggles[0].disabled).toBe(true);
    expect(toggles[1].disabled).toBe(false);
  });

  it('crea un usuario con lo que se llenó en el diálogo', async () => {
    dialogResult = {
      name: 'Sofía',
      email: 'sofia@barberia.com',
      role: 'Staff',
      password: 'inicial-123',
    };
    element().querySelector<HTMLButtonElement>('.header button')!.click();
    await afterTheRequest();

    const request = http.expectOne({ method: 'POST', url: '/api/panel/users' });
    expect(request.request.body).toEqual(dialogResult);
    request.flush({}, { status: 201, statusText: 'Created' });
    await afterTheRequest();
    http.expectOne('/api/panel/users').flush(users());
    expect(notices).toEqual(['Usuario creado.']);
  });

  it('edita con PUT, con la versión que se leyó, y muestra el 409 si alguien guardó antes', async () => {
    dialogResult = { name: 'Recepción', email: 'recepcion@barberia.com', role: 'Owner' };
    rows()[1].querySelector<HTMLButtonElement>('button.edit')!.click();
    await afterTheRequest();

    const request = http.expectOne({ method: 'PUT', url: '/api/panel/users/u2' });
    expect(request.request.body).toEqual({ ...(dialogResult as object), version: 'v2' });
    const title = 'Alguien más guardó cambios aquí mientras editabas.';
    request.flush({ title }, { status: 409, statusText: 'Conflict' });
    await afterTheRequest();
    expect(element().querySelector('.banner')?.textContent).toContain(title);
  });

  it('cambia la contraseña de un usuario', async () => {
    dialogResult = 'otra-clave-9';
    rows()[1].querySelector<HTMLButtonElement>('button.password')!.click();
    await afterTheRequest();

    const request = http.expectOne({ method: 'PUT', url: '/api/panel/users/u2/password' });
    expect(request.request.body).toEqual({ password: 'otra-clave-9' });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await afterTheRequest();
    http.expectOne('/api/panel/users').flush(users());
    expect(notices).toEqual(['Contraseña de Recepción cambiada.']);
  });

  it('la contraseña propia no pasa por la lista: la cambia el otro diálogo, y se recarga', async () => {
    dialogResult = true;
    rows()[0].querySelector<HTMLButtonElement>('button.password')!.click();
    await afterTheRequest();

    http.expectNone('/api/panel/users/u1/password');
    http.expectOne('/api/panel/users').flush(users());
  });

  it('si el correo ya existe, muestra el mensaje de la API', async () => {
    dialogResult = {
      name: 'Otra',
      email: 'admin@barberia.com',
      role: 'Staff',
      password: 'x12345678',
    };
    element().querySelector<HTMLButtonElement>('.header button')!.click();
    await afterTheRequest();

    http
      .expectOne({ method: 'POST', url: '/api/panel/users' })
      .flush(
        { title: 'Ya hay un usuario con ese correo.', status: 409 },
        { status: 409, statusText: 'Conflict' },
      );
    await afterTheRequest();

    expect(element().querySelector('.banner')?.textContent).toContain(
      'Ya hay un usuario con ese correo.',
    );
  });
});
