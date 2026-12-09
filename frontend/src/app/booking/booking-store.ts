import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  Appointment,
  AvailableSlot,
  BookAppointmentRequest,
  Employee,
  Service,
} from '../core/api-models';
import { errorMessage } from '../core/problem-details';

/** El empleado elegido; `id: null` es "cualquiera". */
export interface EmployeeChoice {
  id: string | null;
  name: string;
}

export const AnyEmployee: EmployeeChoice = { id: null, name: 'Cualquiera' };

export interface CustomerData {
  name: string;
  email: string;
  phone: string;
}

/**
 * El estado de una reserva, paso a paso. La página solo muestra este estado y llama a sus métodos; las reglas
 * (qué horas hay libres, si el turno se puede reservar) las decide la API, no el navegador.
 *
 * Las consultas son `httpResource`: se vuelven a pedir solas cuando cambia una señal que leen (el servicio, el
 * empleado o el día), y si cambia otra vez antes de que llegue la respuesta, la petición vieja se cancela.
 */
@Injectable()
export class BookingStore {
  private readonly http = inject(HttpClient);

  readonly service = signal<Service | null>(null);
  readonly employee = signal<EmployeeChoice | null>(null);
  /** El día elegido, "2026-12-10". */
  readonly date = signal<string | null>(null);
  /** La hora elegida, tal como la dio la API ("2026-12-10T09:00:00-05:00"). */
  readonly start = signal<string | null>(null);

  readonly submitting = signal(false);
  readonly error = signal<string | null>(null);
  readonly confirmed = signal<Appointment | null>(null);

  readonly services = httpResource<Service[]>(() => '/api/services');

  readonly employees = httpResource<Employee[]>(() => {
    const service = this.service();
    return service ? `/api/services/${service.id}/employees` : undefined; // undefined = no pedir nada todavía.
  });

  readonly availability = httpResource<AvailableSlot[]>(() => {
    const service = this.service();
    const employee = this.employee();
    const date = this.date();
    if (!service || !employee || !date) return undefined;

    const params: Record<string, string> = { serviceId: service.id, date };
    if (employee.id) params['employeeId'] = employee.id;
    return { url: '/api/availability', params };
  });

  /**
   * Las horas para elegir. Con "cualquiera" la API devuelve un turno por cada empleado libre, así que la misma hora
   * puede venir dos veces; el cliente la ve una sola vez y la API decide con quién queda (D-09).
   */
  readonly times = computed(() => {
    if (!this.availability.hasValue()) return [];
    const starts = this.availability.value().map((slot) => slot.start);
    return [...new Set(starts)].sort();
  });

  selectService(service: Service): void {
    this.service.set(service);
    this.employee.set(null); // Otro servicio puede tener otros empleados.
    this.start.set(null);
    this.error.set(null);
  }

  selectEmployee(employee: EmployeeChoice): void {
    this.employee.set(employee);
    this.start.set(null);
    this.error.set(null);
  }

  selectDate(date: string): void {
    this.date.set(date);
    this.start.set(null);
    this.error.set(null);
  }

  selectStart(start: string): void {
    this.start.set(start);
    this.error.set(null);
  }

  /** Reserva el turno elegido. Devuelve false si no se pudo, con el motivo en `error`. */
  async book(customer: CustomerData): Promise<boolean> {
    const service = this.service();
    const employee = this.employee();
    const start = this.start();
    if (!service || !employee || !start || this.submitting()) return false;

    const request: BookAppointmentRequest = {
      serviceId: service.id,
      employeeId: employee.id,
      start,
      customerName: customer.name,
      customerEmail: customer.email,
      customerPhone: customer.phone,
    };

    this.submitting.set(true);
    this.error.set(null);
    try {
      this.confirmed.set(
        await firstValueFrom(this.http.post<Appointment>('/api/appointments', request)),
      );
      return true;
    } catch (error) {
      this.error.set(errorMessage(error));
      if (error instanceof HttpErrorResponse && error.status === 409) {
        // Alguien tomó ese turno primero: se quita la hora elegida y se piden otra vez las horas libres.
        this.start.set(null);
        this.availability.reload();
      }
      return false;
    } finally {
      this.submitting.set(false);
    }
  }

  /** Vuelve al inicio para reservar otra cita. */
  startOver(): void {
    this.service.set(null);
    this.employee.set(null);
    this.date.set(null);
    this.start.set(null);
    this.error.set(null);
    this.confirmed.set(null);
  }
}
