import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { provideRouter } from '@angular/router';
import { EmployeeSchedule } from '../core/api-models';
import { SchedulePage } from './schedule-page';

const url = '/api/panel/employees/e1/schedule';

const schedule = (): EmployeeSchedule => ({
  employeeId: 'e1',
  employeeName: 'Laura Gómez',
  days: [
    {
      day: 1,
      start: '09:00:00',
      end: '18:00:00',
      breaks: [{ start: '12:00:00', end: '13:00:00' }],
    },
  ],
  daysOff: ['2026-12-24'],
  version: 'v1',
});

describe('SchedulePage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<SchedulePage>;
  let notices: string[];

  const element = () => fixture.nativeElement as HTMLElement;
  const days = () => [...element().querySelectorAll('.day')];
  const saveButton = () => element().querySelector<HTMLButtonElement>('button.save')!;
  const checkbox = (index: number) =>
    days()[index].querySelector<HTMLInputElement>('mat-checkbox input')!;

  // No sirve whenStable: esperaría también la petición que recarga el horario.
  async function afterTheRequest() {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  beforeEach(async () => {
    notices = [];
    TestBed.configureTestingModule({
      imports: [SchedulePage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideNativeDateAdapter(),
        { provide: MatSnackBar, useValue: { open: (message: string) => notices.push(message) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SchedulePage);
    fixture.componentRef.setInput('id', 'e1');
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne(url).flush(schedule());
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  it('muestra la semana de lunes a domingo, los descansos y los días libres', () => {
    expect(element().querySelector('h1')?.textContent).toContain('Laura Gómez');
    expect(days().map((d) => d.querySelector('mat-checkbox')?.textContent?.trim())).toEqual([
      'Lunes',
      'Martes',
      'Miércoles',
      'Jueves',
      'Viernes',
      'Sábado',
      'Domingo',
    ]);
    expect(days()[0].querySelectorAll('.break')).toHaveLength(1);
    expect(days()[1].textContent).toContain('No trabaja');
    expect(element().querySelector('.day-off')?.textContent?.toLowerCase()).toContain(
      '24 de', // En las pruebas no está cargado el español: basta con el día.
    );
    expect(saveButton().disabled).toBe(true);
  });

  it('guarda la semana completa con los días que se activaron', async () => {
    checkbox(1).click(); // El martes empieza a trabajar.
    await fixture.whenStable();
    expect(saveButton().disabled).toBe(false);

    saveButton().click();
    await afterTheRequest();

    const request = http.expectOne({ method: 'PUT', url });
    expect(request.request.body).toEqual({
      days: [
        {
          day: 1,
          start: '09:00:00',
          end: '18:00:00',
          breaks: [{ start: '12:00:00', end: '13:00:00' }],
        },
        { day: 2, start: '09:00:00', end: '18:00:00', breaks: [] },
      ],
      version: 'v1', // La del horario que se leyó (D-27).
    });
    request.flush(schedule());
    await afterTheRequest();
    http.expectOne(url).flush(schedule());
    expect(notices).toEqual(['Horario guardado.']);
  });

  it('agrega y quita descansos', async () => {
    days()[0].querySelector<HTMLButtonElement>('button.add-break')!.click();
    await fixture.whenStable();
    expect(days()[0].querySelectorAll('.break')).toHaveLength(2);

    days()[0].querySelector<HTMLButtonElement>('button.remove-break')!.click();
    await fixture.whenStable();
    expect(days()[0].querySelectorAll('.break')).toHaveLength(1);
  });

  it('si el horario deja citas por fuera, las lista y conserva lo editado para corregirlo', async () => {
    checkbox(0).click(); // El lunes deja de trabajar.
    await fixture.whenStable();
    saveButton().click();
    await afterTheRequest();

    http.expectOne({ method: 'PUT', url }).flush(
      {
        title:
          'Con este horario, Laura Gómez tendría 1 cita confirmada por fuera. Cancélalas primero desde la agenda.',
        appointments: [
          {
            id: 'a1',
            start: '2026-12-14T15:00:00-05:00',
            end: '2026-12-14T15:30:00-05:00',
            serviceName: 'Corte de cabello',
            customerName: 'Ana Pérez',
          },
        ],
      },
      { status: 409, statusText: 'Conflict' },
    );
    await afterTheRequest();

    expect(element().querySelector('app-problem-banner')?.textContent).toContain(
      'Ana Pérez, Corte de cabello',
    );
    expect(days()[0].textContent).toContain('No trabaja');
    expect(saveButton().disabled).toBe(false);
  });

  it('agregar un día libre no borra los cambios de la semana que no se han guardado', async () => {
    checkbox(1).click();
    await fixture.whenStable();
    (fixture.componentInstance as unknown as { newDayOff: { set(d: Date): void } }).newDayOff.set(
      new Date(2026, 11, 31),
    );
    await fixture.whenStable();

    element().querySelector<HTMLButtonElement>('button.add-day-off-button')!.click();
    await afterTheRequest();
    http
      .expectOne({ method: 'POST', url: '/api/panel/employees/e1/days-off/2026-12-31' })
      .flush(schedule());
    await afterTheRequest();
    http.expectOne(url).flush({ ...schedule(), daysOff: ['2026-12-24', '2026-12-31'] });
    await fixture.whenStable();

    expect(element().querySelectorAll('.day-off')).toHaveLength(2);
    expect(days()[1].textContent).not.toContain('No trabaja'); // El martes sigue activado, sin guardar.
    expect(saveButton().disabled).toBe(false);
  });

  it('quita un día libre', async () => {
    element().querySelector<HTMLButtonElement>('.day-off button')!.click();
    await afterTheRequest();

    http
      .expectOne({ method: 'DELETE', url: '/api/panel/employees/e1/days-off/2026-12-24' })
      .flush(schedule());
    await afterTheRequest();
    http.expectOne(url).flush({ ...schedule(), daysOff: [] });
    expect(notices).toEqual(['Día libre quitado.']);
  });
});
