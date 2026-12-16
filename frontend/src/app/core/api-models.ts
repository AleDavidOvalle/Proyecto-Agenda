import { PanelRole } from './auth/auth-session';

// Los contratos de la API (los DTOs del backend). Las horas llegan en la zona horaria del negocio, con su
// desfase, por ejemplo "2026-12-10T09:00:00-05:00".

export interface Service {
  id: string;
  name: string;
  durationMinutes: number;
  price: number;
}

/** Un servicio como lo ve el panel: también los inactivos. */
export interface AdminService extends Service {
  isActive: boolean;
  /** La versión que se leyó (D-27): se devuelve al editar, y si alguien guardó antes, la API responde 409. */
  version: string;
}

/** Un empleado como lo ve el panel: también los inactivos, con los servicios que presta. */
export interface AdminEmployee {
  id: string;
  name: string;
  isActive: boolean;
  serviceIds: string[];
  /** La versión que se leyó (D-27): se devuelve al editar, y si alguien guardó antes, la API responde 409. */
  version: string;
}

/** Lo que se envía para crear o editar un empleado. */
export interface SaveEmployee {
  name: string;
  serviceIds: string[];
}

/** Una cita confirmada que impide un cambio (409, D-21): hay que cancelarla primero. */
export interface AppointmentInTheWay {
  id: string;
  start: string;
  end: string;
  serviceName: string;
  customerName: string;
}

/** Un día de la semana en que el empleado trabaja. `day`: 0 = domingo … 6 = sábado. Horas "09:00:00". */
export interface WorkingDay {
  day: number;
  start: string;
  end: string;
  breaks: TimeRange[];
}

/** El horario de un empleado: los días que trabaja y sus días libres de hoy en adelante ("2026-12-24"). */
export interface EmployeeSchedule {
  employeeId: string;
  employeeName: string;
  days: WorkingDay[];
  daysOff: string[];
  /** La versión que se leyó (D-27): se devuelve al editar, y si alguien guardó antes, la API responde 409. */
  version: string;
}

/** Un usuario del panel como lo ve el dueño (D-26); `isYou` marca a quien está consultando. */
export interface AdminUser {
  id: string;
  name: string;
  email: string;
  role: PanelRole;
  isActive: boolean;
  isYou: boolean;
  /** La versión que se leyó (D-27): se devuelve al editar, y si alguien guardó antes, la API responde 409. */
  version: string;
}

/** Crear un usuario lleva contraseña inicial; editarlo, no (la contraseña se cambia aparte). */
export interface SaveUser {
  name: string;
  email: string;
  role: PanelRole;
  password?: string;
}

/** Lo que se envía para crear o editar un servicio. */
export interface SaveService {
  name: string;
  durationMinutes: number;
  price: number;
}

export interface Employee {
  id: string;
  name: string;
}

export interface AvailableSlot {
  employeeId: string;
  employeeName: string;
  start: string;
}

export interface BookAppointmentRequest {
  serviceId: string;
  /** null = "cualquiera": la API asigna al primer empleado libre (D-09). */
  employeeId: string | null;
  start: string;
  customerName: string;
  customerEmail: string;
  customerPhone: string;
}

export interface Appointment {
  id: string;
  serviceName: string;
  employeeId: string;
  employeeName: string;
  start: string;
  end: string;
  status: string;
}

/** El formato de error de la API (D-08): el mensaje para el usuario va en `title`, en español. */
export interface ProblemDetails {
  status?: number;
  title?: string;
}

/** Una cita como la ve el negocio en el panel, con los datos de contacto del cliente. */
/** Un cambio de estado de una cita (D-24); `staffUserName` es null si lo hizo el cliente. */
export interface PanelStatusChange {
  at: string;
  status: string;
  staffUserName: string | null;
}

export interface PanelAppointment {
  id: string;
  start: string;
  end: string;
  status: string;
  serviceId: string;
  serviceName: string;
  employeeId: string;
  employeeName: string;
  customerName: string;
  customerEmail: string;
  customerPhone: string;
  /** Del cambio más viejo al más nuevo; el primero es la reserva. */
  history: PanelStatusChange[];
}

/** Un rango de horas del día en la hora del negocio: "09:00:00". */
export interface TimeRange {
  start: string;
  end: string;
}

/** Un empleado en la agenda del día; sin horario si ese día no trabaja. */
export interface PanelEmployee {
  id: string;
  name: string;
  workingIntervals: TimeRange[];
}

/** La agenda de un día en el panel. `now` es la hora actual en la zona del negocio. */
export interface PanelDay {
  date: string;
  now: string;
  employees: PanelEmployee[];
  appointments: PanelAppointment[];
}

/** El horario de un empleado en un día de la semana; sin horario si ese día no trabaja. */
export interface PanelEmployeeDay {
  date: string;
  workingIntervals: TimeRange[];
}

/** Un empleado en la agenda de la semana, con su horario de cada día, de lunes a domingo. */
export interface PanelWeekEmployee {
  id: string;
  name: string;
  days: PanelEmployeeDay[];
}

/** La agenda de una semana en el panel (D-22): de lunes (`start`) a domingo (`end`). */
export interface PanelWeek {
  start: string;
  end: string;
  now: string;
  employees: PanelWeekEmployee[];
  appointments: PanelAppointment[];
}
