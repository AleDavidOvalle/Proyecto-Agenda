import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AvailableSlot, Service } from '../core/api-models';
import { AnyEmployee, BookingStore } from './booking-store';

const Haircut: Service = { id: 'corte', name: 'Corte', durationMinutes: 30, price: 25000 };
const Customer = { name: 'Ana Pérez', email: 'ana@correo.com', phone: '3001234567' };

describe('BookingStore', () => {
  let store: BookingStore;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [BookingStore, provideHttpClient(), provideHttpClientTesting()],
    });
    store = TestBed.inject(BookingStore);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify()); // Falla si quedó alguna petición sin revisar.

  /** Deja que los httpResource lancen sus peticiones (corren después de que cambian las señales). */
  const settle = () => TestBed.tick();

  /** Responde las peticiones pendientes de servicios y empleados para llegar al paso de las horas. */
  function chooseAnyEmployeeOn(date: string): void {
    settle();
    http.expectOne('/api/services').flush([Haircut]);
    store.selectService(Haircut);
    settle();
    http.expectOne('/api/services/corte/employees').flush([]);
    store.selectEmployee(AnyEmployee);
    store.selectDate(date);
    settle();
  }

  it('con "cualquiera" pide las horas sin empleado y muestra cada hora una sola vez', async () => {
    chooseAnyEmployeeOn('2026-12-10');

    const request = http.expectOne((r) => r.url === '/api/availability');
    expect(request.request.params.get('serviceId')).toBe('corte');
    expect(request.request.params.get('date')).toBe('2026-12-10');
    expect(request.request.params.has('employeeId')).toBe(false);

    const slots: AvailableSlot[] = [
      { employeeId: 'laura', employeeName: 'Laura', start: '2026-12-10T09:30:00-05:00' },
      { employeeId: 'laura', employeeName: 'Laura', start: '2026-12-10T09:00:00-05:00' },
      { employeeId: 'pedro', employeeName: 'Pedro', start: '2026-12-10T09:00:00-05:00' },
    ];
    request.flush(slots);
    await TestBed.inject(ApplicationRef).whenStable();

    expect(store.times()).toEqual(['2026-12-10T09:00:00-05:00', '2026-12-10T09:30:00-05:00']);
  });

  it('al reservar con "cualquiera" manda employeeId null para que la API elija (D-09)', async () => {
    chooseAnyEmployeeOn('2026-12-10');
    http.expectOne((r) => r.url === '/api/availability').flush([]);
    store.selectStart('2026-12-10T09:00:00-05:00');

    const booking = store.book(Customer);
    const request = http.expectOne('/api/appointments');
    expect(request.request.body).toEqual({
      serviceId: 'corte',
      employeeId: null,
      start: '2026-12-10T09:00:00-05:00',
      customerName: 'Ana Pérez',
      customerEmail: 'ana@correo.com',
      customerPhone: '3001234567',
    });
    request.flush({
      id: 'cita-1',
      serviceName: 'Corte',
      employeeName: 'Laura',
      start: '2026-12-10T09:00:00-05:00',
    });

    expect(await booking).toBe(true);
    expect(store.confirmed()?.id).toBe('cita-1');
  });

  it('si otro cliente tomó el turno (409), quita la hora elegida y vuelve a pedir las horas libres', async () => {
    chooseAnyEmployeeOn('2026-12-10');
    http.expectOne((r) => r.url === '/api/availability').flush([]);
    store.selectStart('2026-12-10T09:00:00-05:00');

    const booking = store.book(Customer);
    http
      .expectOne('/api/appointments')
      .flush(
        { status: 409, title: 'Alguien acaba de reservar ese turno. Elige otro.' },
        { status: 409, statusText: 'Conflict' },
      );

    expect(await booking).toBe(false);
    expect(store.error()).toBe('Alguien acaba de reservar ese turno. Elige otro.');
    expect(store.start()).toBeNull();
    expect(store.confirmed()).toBeNull();

    settle();
    http.expectOne((r) => r.url === '/api/availability').flush([]); // La recarga.
  });

  it('si la API rechaza los datos (400), muestra su mensaje y conserva la hora elegida', async () => {
    chooseAnyEmployeeOn('2026-12-10');
    http.expectOne((r) => r.url === '/api/availability').flush([]);
    store.selectStart('2026-12-10T09:00:00-05:00');

    const booking = store.book({ ...Customer, email: 'no-es-correo' });
    http
      .expectOne('/api/appointments')
      .flush(
        { status: 400, title: 'El correo no es válido.' },
        { status: 400, statusText: 'Bad Request' },
      );

    expect(await booking).toBe(false);
    expect(store.error()).toBe('El correo no es válido.');
    expect(store.start()).toBe('2026-12-10T09:00:00-05:00');
  });

  it('al cambiar de servicio se borra lo elegido después, porque puede no aplicar al nuevo', () => {
    chooseAnyEmployeeOn('2026-12-10');
    http.expectOne((r) => r.url === '/api/availability').flush([]);
    store.selectStart('2026-12-10T09:00:00-05:00');

    store.selectService({ ...Haircut, id: 'barba', name: 'Barba' });
    settle();
    http.expectOne('/api/services/barba/employees').flush([]);

    expect(store.employee()).toBeNull();
    expect(store.start()).toBeNull();
  });
});
