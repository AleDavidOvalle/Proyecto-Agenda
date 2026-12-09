import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { provideRouter } from '@angular/router';
import { toIsoDate } from '../core/business-time';
import { AgendaLive, AgendaLiveHandlers } from '../core/realtime/agenda-live';
import { AgendaPage } from './agenda-page';

describe('AgendaPage en vivo', () => {
  let http: HttpTestingController;
  let handlers: AgendaLiveHandlers;
  const today = toIsoDate(new Date());

  beforeEach(async () => {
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
    const fixture = TestBed.createComponent(AgendaPage);
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne((r) => r.url === '/api/panel/appointments').flush([]); // La carga inicial.
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  it('si llega un aviso del día que se está mirando, vuelve a pedir la agenda', () => {
    handlers.agendaChanged(today);
    TestBed.tick();

    const reload = http.expectOne((r) => r.url === '/api/panel/appointments');
    expect(reload.request.params.get('date')).toBe(today);
    reload.flush([]);
  });

  it('si el aviso es de otro día, no pide nada', () => {
    handlers.agendaChanged('2000-01-01');
    TestBed.tick();

    http.expectNone((r) => r.url === '/api/panel/appointments');
  });

  it('al reconectarse vuelve a pedir la agenda, por si se perdió algún aviso', () => {
    handlers.reconnected();
    TestBed.tick();

    http.expectOne((r) => r.url === '/api/panel/appointments').flush([]);
  });
});
