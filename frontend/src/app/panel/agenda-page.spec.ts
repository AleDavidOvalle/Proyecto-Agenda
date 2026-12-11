import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import { provideRouter } from '@angular/router';
import { PanelAppointment, PanelDay } from '../core/api-models';
import { toIsoDate } from '../core/business-time';
import { AgendaLive, AgendaLiveHandlers } from '../core/realtime/agenda-live';
import { AgendaPage } from './agenda-page';

const today = toIsoDate(new Date());

const appointment = (
  id: string,
  start: string,
  end: string,
  status: string,
  customerName: string,
  history: PanelAppointment['history'] = [],
) =>
  ({
    id,
    start: `${today}T${start}:00-05:00`,
    end: `${today}T${end}:00-05:00`,
    status,
    serviceId: 's',
    serviceName: 'Corte de cabello',
    employeeId: 'laura',
    employeeName: 'Laura Gómez',
    customerName,
    customerEmail: 'ana@correo.com',
    customerPhone: '3001234567',
    history,
  }) as PanelAppointment;

const emptyDay = (): PanelDay => ({
  date: today,
  now: `${today}T08:00:00-05:00`,
  employees: [],
  appointments: [],
});

const fullDay = (): PanelDay => ({
  date: today,
  now: `${today}T08:00:00-05:00`,
  employees: [
    {
      id: 'laura',
      name: 'Laura Gómez',
      workingIntervals: [
        { start: '09:00:00', end: '12:00:00' },
        { start: '13:00:00', end: '18:00:00' },
      ],
    },
    { id: 'pedro', name: 'Pedro Ruiz', workingIntervals: [] },
  ],
  appointments: [
    appointment('a1', '09:15', '09:45', 'Confirmed', 'Ana Pérez'),
    appointment('a2', '10:00', '10:30', 'Cancelled', 'Carlos Díaz', [
      { at: `${today}T07:05:00-05:00`, status: 'Confirmed', staffUserName: null },
      { at: `${today}T08:40:00-05:00`, status: 'Cancelled', staffUserName: 'Marta Ruiz' },
    ]),
  ],
});

describe('AgendaPage', () => {
  let http: HttpTestingController;
  let handlers: AgendaLiveHandlers;
  let fixture: ComponentFixture<AgendaPage>;
  let dialogAnswer: boolean;
  let notices: string[];

  const element = () => fixture.nativeElement as HTMLElement;

  async function load(day: PanelDay) {
    http.expectOne((r) => r.url === '/api/panel/agenda').flush(day);
    await fixture.whenStable();
  }

  beforeEach(() => {
    notices = [];
    const fakeLive = {
      status: () => 'live',
      connect: (h: AgendaLiveHandlers) => (handlers = h),
    };
    TestBed.configureTestingModule({
      imports: [AgendaPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideNativeDateAdapter(),
        // El diálogo de "¿cancelar la cita?" responde lo que diga cada prueba.
        { provide: MatDialog, useValue: { open: () => ({ afterClosed: () => of(dialogAnswer) }) } },
        { provide: MatSnackBar, useValue: { open: (message: string) => notices.push(message) } },
      ],
    }).overrideComponent(AgendaPage, {
      set: { providers: [{ provide: AgendaLive, useValue: fakeLive }] },
    });

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AgendaPage);
    fixture.detectChanges();
    TestBed.tick();
  });

  afterEach(() => http.verify());

  it('se abre en el día que llega en ?fecha=', async () => {
    await load(fullDay());

    fixture.componentRef.setInput('fecha', '2026-12-24');
    TestBed.tick();

    expect(http.expectOne((r) => r.url === '/api/panel/agenda').request.params.get('date')).toBe(
      '2026-12-24',
    );
  });

  describe('vista de día', () => {
    beforeEach(() => load(fullDay()));

    it('muestra una columna por empleado, con su horario o "No trabaja hoy"', () => {
      const headers = [...element().querySelectorAll('.column-header')].map((h) => h.textContent);

      expect(headers[0]).toContain('Laura Gómez');
      expect(headers[0]).toContain('9:00 – 18:00');
      expect(headers[1]).toContain('Pedro Ruiz');
      expect(headers[1]).toContain('No trabaja hoy');
    });

    it('ubica cada cita según su hora y su duración', () => {
      // La agenda empieza a las 9:00; 9:15 está 15 min más abajo y 30 min miden 48 px (menos 2 px de aire).
      const block = element().querySelector<HTMLElement>('.block')!;

      expect(block.textContent).toContain('Ana Pérez');
      expect(block.style.top).toBe('25px');
      expect(block.style.height).toBe('46px');
    });

    it('esconde las canceladas, pero las cuenta aparte', () => {
      expect(element().textContent).not.toContain('Carlos Díaz');
      const stats = [...element().querySelectorAll('.stat')].map((s) =>
        [...s.querySelectorAll('span')].map((x) => x.textContent?.trim()).join(' '),
      );
      expect(stats).toEqual(['1 cita', '1 confirmadas', '0 atendidas', '1 canceladas']);
    });

    it('al tocar una cita muestra los datos de contacto del cliente', async () => {
      element().querySelector<HTMLButtonElement>('.block')!.click();
      await fixture.whenStable();

      const detail = element().querySelector('.detail')?.textContent;
      expect(detail).toContain('Ana Pérez');
      expect(detail).toContain('3001234567');
      expect(detail).toContain('ana@correo.com');
    });

    it('el detalle muestra quién cambió el estado y cuándo, en orden', async () => {
      element().querySelector<HTMLButtonElement>('.toggle button')!.click();
      await fixture.whenStable();
      const cancelled = [...element().querySelectorAll<HTMLButtonElement>('.block')].find((b) =>
        b.textContent?.includes('Carlos Díaz'),
      );
      cancelled!.click();
      await fixture.whenStable();

      const items = [...element().querySelectorAll('.history-list li')].map((li) =>
        li.textContent?.replace(/\s+/g, ' ').trim(),
      );
      expect(items).toHaveLength(2);
      expect(items[0]).toMatch(/^Reservada por el cliente .*7:05/);
      expect(items[1]).toMatch(/^Cancelada por Marta Ruiz .*8:40/);
    });

    it('si la cita no tiene historial lo dice, en vez de dejar la sección vacía', async () => {
      element().querySelector<HTMLButtonElement>('.block')!.click();
      await fixture.whenStable();

      expect(element().querySelector('.history-empty')?.textContent).toContain(
        'antes de que se guardara el historial',
      );
    });
  });

  describe('en vivo', () => {
    beforeEach(() => load(emptyDay()));

    it('si llega un aviso del día que se está mirando, vuelve a pedir la agenda', () => {
      handlers.agendaChanged(today);
      TestBed.tick();

      const reload = http.expectOne((r) => r.url === '/api/panel/agenda');
      expect(reload.request.params.get('date')).toBe(today);
      reload.flush(emptyDay());
    });

    it('si el aviso es de otro día, no pide nada', () => {
      handlers.agendaChanged('2000-01-01');
      TestBed.tick();

      http.expectNone((r) => r.url === '/api/panel/agenda');
    });

    it('al reconectarse vuelve a pedir la agenda, por si se perdió algún aviso', () => {
      handlers.reconnected();
      TestBed.tick();

      http.expectOne((r) => r.url === '/api/panel/agenda').flush(emptyDay());
    });
  });

  describe('cambiar el estado (D-20)', () => {
    // Una cita que ya empezó y otra que todavía no: la vista solo usa la hora, la fecha decide si ya empezó.
    const started = {
      ...appointment('a1', '09:00', '09:30', 'Confirmed', 'Ana Pérez'),
      start: '2000-01-01T09:00:00-05:00',
    };
    const upcoming = {
      ...appointment('a2', '11:00', '11:30', 'Confirmed', 'Luis Mora'),
      start: '2999-01-01T11:00:00-05:00',
    };

    const buttons = () => [
      ...element().querySelectorAll<HTMLButtonElement>('.detail-actions button'),
    ];
    const button = (text: string) => buttons().find((b) => b.textContent?.includes(text))!;

    async function open(customerName: string) {
      [...element().querySelectorAll<HTMLButtonElement>('.block')]
        .find((b) => b.textContent?.includes(customerName))!
        .click();
      await fixture.whenStable();
    }

    // Después del POST la página vuelve a pedir la agenda. No sirve whenStable: esperaría también esa petición, que
    // sigue abierta hasta que la prueba la responda.
    async function afterThePost() {
      await new Promise((resolve) => setTimeout(resolve));
      TestBed.tick();
    }

    beforeEach(() => load({ ...fullDay(), appointments: [started, upcoming] }));

    it('antes de la hora de la cita solo deja cancelar', async () => {
      await open('Luis Mora');

      expect(button('Atendida').disabled).toBe(true);
      expect(button('No asistió').disabled).toBe(true);
      expect(button('Cancelar cita').disabled).toBe(false);
      expect(element().querySelector('.detail-hint')?.textContent).toContain(
        'se activan a la hora de la cita',
      );
    });

    it('marca como atendida y vuelve a pedir la agenda', async () => {
      await open('Ana Pérez');
      button('Atendida').click();

      http
        .expectOne({ method: 'POST', url: '/api/panel/appointments/a1/attended' })
        .flush(null, { status: 204, statusText: 'No Content' });
      await afterThePost();
      http.expectOne((r) => r.url === '/api/panel/agenda').flush(fullDay());
      expect(notices).toEqual(['Cita marcada como atendida.']);
    });

    it('cancelar pide confirmación: si dice que no, no se envía nada', async () => {
      dialogAnswer = false;
      await open('Luis Mora');
      button('Cancelar cita').click();
      await fixture.whenStable();

      http.expectNone((r) => r.url.startsWith('/api/panel/appointments'));
    });

    it('si confirma, cancela', async () => {
      dialogAnswer = true;
      await open('Luis Mora');
      button('Cancelar cita').click();
      await fixture.whenStable();

      http
        .expectOne({ method: 'POST', url: '/api/panel/appointments/a2/cancel' })
        .flush(null, { status: 204, statusText: 'No Content' });
      await afterThePost();
      http.expectOne((r) => r.url === '/api/panel/agenda').flush(fullDay());
      expect(notices).toEqual(['Cita cancelada. Le enviamos un correo al cliente.']);
    });

    it('si la API rechaza el cambio, muestra su mensaje', async () => {
      await open('Ana Pérez');
      button('No asistió').click();

      http
        .expectOne('/api/panel/appointments/a1/no-show')
        .flush(
          { title: 'Solo se puede cambiar una cita que está confirmada.' },
          { status: 400, statusText: 'Bad Request' },
        );
      await fixture.whenStable();

      expect(element().querySelector('.detail-error')?.textContent).toContain(
        'Solo se puede cambiar una cita que está confirmada.',
      );
    });
  });
});
