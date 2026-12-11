import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { provideRouter } from '@angular/router';
import { PanelAppointment, PanelWeek, PanelWeekEmployee } from '../core/api-models';
import { AgendaLive, AgendaLiveHandlers } from '../core/realtime/agenda-live';
import { WeekPage } from './week-page';

// La semana del lunes 7 al domingo 13 de diciembre de 2026.
const Monday = '2026-12-07';

const appointment = (
  id: string,
  employeeId: string,
  date: string,
  start: string,
  end: string,
  customerName: string,
  status = 'Confirmed',
) =>
  ({
    id,
    start: `${date}T${start}:00-05:00`,
    end: `${date}T${end}:00-05:00`,
    status,
    serviceId: 's',
    serviceName: 'Corte de cabello',
    employeeId,
    employeeName: employeeId,
    customerName,
    customerEmail: 'ana@correo.com',
    customerPhone: '3001234567',
    history: [],
  }) as PanelAppointment;

/** Trabaja de 9:00 a 18:00 de lunes a sábado; el domingo, no. */
const employee = (id: string, name: string): PanelWeekEmployee => ({
  id,
  name,
  days: ['07', '08', '09', '10', '11', '12', '13'].map((day) => ({
    date: `2026-12-${day}`,
    workingIntervals: day === '13' ? [] : [{ start: '09:00:00', end: '18:00:00' }],
  })),
});

const week = (): PanelWeek => ({
  start: Monday,
  end: '2026-12-13',
  now: '2026-12-09T08:00:00-05:00',
  employees: [employee('laura', 'Laura Gómez'), employee('pedro', 'Pedro Ruiz')],
  appointments: [
    appointment('a1', 'laura', '2026-12-09', '09:15', '10:00', 'Ana Pérez'),
    appointment('a2', 'laura', '2026-12-10', '11:00', '11:30', 'Carlos Díaz', 'Cancelled'),
    appointment('a3', 'pedro', '2026-12-08', '10:00', '11:00', 'Luis Mora'),
  ],
});

describe('WeekPage', () => {
  let http: HttpTestingController;
  let handlers: AgendaLiveHandlers;
  let fixture: ComponentFixture<WeekPage>;

  const element = () => fixture.nativeElement as HTMLElement;
  const headers = () =>
    [...element().querySelectorAll('.day-header')].map((h) =>
      h.textContent?.replace(/\s+/g, ' ').trim(),
    );
  /** El cliente de cada cita que se ve, con el índice de su columna (0 = lunes). */
  const visible = () =>
    [...element().querySelectorAll('.lane')].flatMap((lane, i) =>
      [...lane.querySelectorAll('.block-customer')].map((c) => `${i}:${c.textContent?.trim()}`),
    );

  async function load(data: PanelWeek = week()) {
    http.expectOne((r) => r.url === '/api/panel/agenda/week').flush(data);
    await fixture.whenStable();
  }

  beforeEach(() => {
    const fakeLive = {
      status: () => 'live',
      connect: (h: AgendaLiveHandlers) => (handlers = h),
    };
    TestBed.configureTestingModule({
      imports: [WeekPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideNativeDateAdapter(),
        { provide: MatDialog, useValue: {} },
        { provide: MatSnackBar, useValue: {} },
      ],
    }).overrideComponent(WeekPage, {
      set: { providers: [{ provide: AgendaLive, useValue: fakeLive }] },
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(WeekPage);
    fixture.componentRef.setInput('fecha', '2026-12-09');
    fixture.detectChanges();
    TestBed.tick();
  });

  afterEach(() => http.verify());

  it('pide la semana del día que llega en ?fecha=', async () => {
    const request = http.expectOne((r) => r.url === '/api/panel/agenda/week');
    expect(request.request.params.get('date')).toBe('2026-12-09');
    request.flush(week());
    await fixture.whenStable();

    // Las pruebas corren sin el idioma de la app: se revisan los números, no el nombre del mes.
    expect(element().querySelector('h1')?.textContent).toContain('7 – 13 de');
  });

  describe('vista de semana', () => {
    beforeEach(() => load());

    it('muestra una columna por día, de lunes a domingo, con el horario o "No trabaja"', () => {
      const days = headers();

      expect(days).toHaveLength(7);
      expect(days[0]).toMatch(/7 9:00 – 18:00$/);
      expect(days[6]).toMatch(/13 No trabaja$/);
    });

    it('cada día lleva a su vista de día', () => {
      const links = [...element().querySelectorAll('a.day-header')].map((a) =>
        a.getAttribute('href'),
      );

      expect(links[0]).toBe('/panel?fecha=2026-12-07');
      expect(links[6]).toBe('/panel?fecha=2026-12-13');
    });

    it('muestra al primer empleado, cada cita en la columna de su día y sin las canceladas', () => {
      expect(visible()).toEqual(['2:Ana Pérez']);

      // El tablero empieza a las 9:00: 9:15 queda 15 min más abajo (24 px) y 45 min miden 72 px (menos 2 de aire).
      const block = element().querySelector<HTMLElement>('.block')!;
      expect(block.style.top).toBe('25px');
      expect(block.style.height).toBe('70px');
    });

    it('cuenta las citas de la semana del empleado elegido', () => {
      const stats = [...element().querySelectorAll('.stat')].map((s) =>
        [...s.querySelectorAll('span')].map((x) => x.textContent?.trim()).join(' '),
      );

      expect(stats).toEqual(['1 cita', '1 confirmadas', '0 atendidas', '1 canceladas']);
    });

    it('al elegir otro empleado muestra su semana', async () => {
      [...element().querySelectorAll<HTMLButtonElement>('mat-button-toggle button')]
        .find((b) => b.textContent?.includes('Pedro Ruiz'))!
        .click();
      await fixture.whenStable();

      expect(visible()).toEqual(['1:Luis Mora']);
    });

    it('con "Mostrar canceladas" aparecen las canceladas', async () => {
      element().querySelector<HTMLButtonElement>('mat-slide-toggle button')!.click();
      await fixture.whenStable();

      expect(visible()).toEqual(['2:Ana Pérez', '3:Carlos Díaz']);
    });

    it('al tocar una cita muestra los datos de contacto del cliente', async () => {
      element().querySelector<HTMLButtonElement>('.block')!.click();
      await fixture.whenStable();

      const detail = element().querySelector('.detail')?.textContent;
      expect(detail).toContain('Ana Pérez');
      expect(detail).toContain('3001234567');
    });

    it('la flecha de la derecha pide la semana siguiente', () => {
      element().querySelector<HTMLButtonElement>('button[aria-label="Semana siguiente"]')!.click();
      TestBed.tick();

      const next = http.expectOne((r) => r.url === '/api/panel/agenda/week');
      expect(next.request.params.get('date')).toBe('2026-12-16');
      next.flush(week());
    });
  });

  it('?empleado= abre la semana de ese empleado', async () => {
    fixture.componentRef.setInput('empleado', 'pedro');
    await load();

    expect(visible()).toEqual(['1:Luis Mora']);
  });

  describe('en vivo', () => {
    beforeEach(() => load());

    it('si llega un aviso de un día de la semana, vuelve a pedirla', () => {
      handlers.agendaChanged('2026-12-13');
      TestBed.tick();

      http.expectOne((r) => r.url === '/api/panel/agenda/week').flush(week());
    });

    it('si el aviso es de otra semana, no pide nada', () => {
      handlers.agendaChanged('2026-12-14');
      TestBed.tick();

      http.expectNone((r) => r.url === '/api/panel/agenda/week');
    });
  });
});
