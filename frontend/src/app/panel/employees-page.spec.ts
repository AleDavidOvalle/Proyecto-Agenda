import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AdminEmployee, AdminService, SaveEmployee } from '../core/api-models';
import { EmployeeDialogData } from './employee-dialog';
import { EmployeesPage } from './employees-page';

const services = (): AdminService[] => [
  {
    id: 's1',
    name: 'Corte de cabello',
    durationMinutes: 30,
    price: 25000,
    isActive: true,
    version: 'v1',
  },
  {
    id: 's2',
    name: 'Arreglo de barba',
    durationMinutes: 15,
    price: 15000,
    isActive: true,
    version: 'v1',
  },
];

const employees = (): AdminEmployee[] => [
  { id: 'e1', name: 'Laura Gómez', isActive: true, serviceIds: ['s1', 's2'], version: 'v1' },
  { id: 'e2', name: 'Pedro Ruiz', isActive: false, serviceIds: [], version: 'v1' },
];

describe('EmployeesPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<EmployeesPage>;
  let dialogResult: SaveEmployee | undefined;
  let dialogData: EmployeeDialogData | undefined;
  let notices: string[];

  const element = () => fixture.nativeElement as HTMLElement;
  const rows = () => [...element().querySelectorAll('.row:not(.head)')];

  // No sirve whenStable: esperaría también la petición que recarga la lista.
  async function afterTheRequest() {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  beforeEach(async () => {
    notices = [];
    TestBed.configureTestingModule({
      imports: [EmployeesPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: MatDialog,
          useValue: {
            open: (_: unknown, config: { data: EmployeeDialogData }) => {
              dialogData = config.data;
              return { afterClosed: () => of(dialogResult) };
            },
          },
        },
        { provide: MatSnackBar, useValue: { open: (message: string) => notices.push(message) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(EmployeesPage);
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne('/api/panel/employees').flush(employees());
    http.expectOne('/api/panel/services').flush(services());
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  it('muestra todos los empleados con sus servicios y su estado', () => {
    expect(rows()[0].querySelector('.avatar')?.textContent).toBe('LG');
    expect([...rows()[0].querySelectorAll('.chip')].map((c) => c.textContent)).toEqual([
      'Corte de cabello',
      'Arreglo de barba',
    ]);
    expect(rows()[1].textContent).toContain('Ningún servicio todavía');
    expect(rows()[1].classList).toContain('inactive');
    expect(element().querySelector('.footnote')?.textContent).toContain('1 de 2');
  });

  it('crea un empleado con los servicios elegidos en el diálogo', async () => {
    dialogResult = { name: 'Sofía', serviceIds: ['s1'] };
    element().querySelector<HTMLButtonElement>('.header button')!.click();
    await afterTheRequest();

    expect(dialogData?.services.map((s) => s.id)).toEqual(['s1', 's2']);
    const request = http.expectOne({ method: 'POST', url: '/api/panel/employees' });
    expect(request.request.body).toEqual(dialogResult);
    request.flush({}, { status: 201, statusText: 'Created' });
    await afterTheRequest();
    http.expectOne('/api/panel/employees').flush(employees());
    expect(notices).toEqual(['Empleado creado.']);
  });

  it('edita con PUT al empleado elegido', async () => {
    dialogResult = { name: 'Laura', serviceIds: ['s2'] };
    rows()[0].querySelector<HTMLButtonElement>('button.edit')!.click();
    await afterTheRequest();

    expect(dialogData?.employee?.id).toBe('e1');
    const request = http.expectOne({ method: 'PUT', url: '/api/panel/employees/e1' });
    expect(request.request.body.version).toBe('v1'); // La que se leyó (D-27).
    request.flush({});
    await afterTheRequest();
    http.expectOne('/api/panel/employees').flush(employees());
  });

  it('si no se puede desactivar por citas pendientes, las lista con un link a su día en la agenda', async () => {
    rows()[0].querySelector<HTMLButtonElement>('mat-slide-toggle button')!.click();
    await afterTheRequest();

    http.expectOne({ method: 'POST', url: '/api/panel/employees/e1/deactivate' }).flush(
      {
        title:
          'Laura Gómez tiene 1 cita confirmada por delante. Cancélalas primero desde la agenda.',
        appointments: [
          {
            id: 'a1',
            start: '2026-12-11T15:00:00-05:00',
            end: '2026-12-11T15:30:00-05:00',
            serviceName: 'Corte de cabello',
            customerName: 'Ana Pérez',
          },
        ],
      },
      { status: 409, statusText: 'Conflict' },
    );
    await afterTheRequest();

    // Laura sigue activa: el interruptor vuelve a quedar encendido.
    expect(rows()[0].querySelector('mat-slide-toggle button')?.getAttribute('aria-checked')).toBe(
      'true',
    );

    const banner = element().querySelector('.banner')!;
    expect(banner.textContent).toContain('Cancélalas primero desde la agenda.');
    const item = banner.querySelector('li')!;
    expect(item.textContent).toContain('Ana Pérez, Corte de cabello');
    expect(item.textContent).toContain('3:00'); // La hora del negocio, no la del navegador.
    expect(item.querySelector('a')?.getAttribute('href')).toBe('/panel?fecha=2026-12-11');
    expect(notices).toEqual([]);
  });
});
