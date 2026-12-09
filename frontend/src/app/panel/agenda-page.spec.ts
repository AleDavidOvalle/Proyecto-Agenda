import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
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
    appointment('a2', '10:00', '10:30', 'Cancelled', 'Carlos Díaz'),
  ],
});

describe('AgendaPage', () => {
  let http: HttpTestingController;
  let handlers: AgendaLiveHandlers;
  let fixture: ComponentFixture<AgendaPage>;

  const element = () => fixture.nativeElement as HTMLElement;

  async function load(day: PanelDay) {
    http.expectOne((r) => r.url === '/api/panel/agenda').flush(day);
    await fixture.whenStable();
  }

  beforeEach(() => {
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
});
