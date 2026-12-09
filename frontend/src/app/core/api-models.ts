// Los contratos de la API (los DTOs del backend). Las horas llegan en la zona horaria del negocio, con su
// desfase, por ejemplo "2026-12-10T09:00:00-05:00".

export interface Service {
  id: string;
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
}
