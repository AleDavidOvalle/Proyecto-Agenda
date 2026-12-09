import { DatePipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import {
  Component,
  computed,
  DestroyRef,
  inject,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { firstValueFrom } from 'rxjs';
import { PanelAppointment, PanelDay } from '../core/api-models';
import { statusLabel } from '../core/appointment-status';
import { addDays, fromIsoDate, offsetOf, toIsoDate } from '../core/business-time';
import { errorMessage } from '../core/problem-details';
import { AgendaLive } from '../core/realtime/agenda-live';
import {
  businessNow,
  hourMarks,
  initials,
  minutesOfDateTime,
  minutesOfTime,
  offsetMinutes,
  PixelsPerMinute,
  placement,
  visibleRange,
} from './agenda-layout';
import { CancelDialog } from './cancel-dialog';

/** Lo que el negocio puede hacer con una cita confirmada (D-20), y el aviso que se muestra después. */
type StatusAction = 'attended' | 'no-show' | 'cancel';

const ActionDone: Record<StatusAction, string> = {
  attended: 'Cita marcada como atendida.',
  'no-show': 'Cita marcada como "no asistió".',
  cancel: 'Cita cancelada. Le enviamos un correo al cliente.',
};

/** Un bloque ya ubicado en la vista de día. */
interface Block {
  appointment: PanelAppointment;
  top: number;
  height: number;
  compact: boolean;
}

@Component({
  selector: 'app-agenda-page',
  imports: [
    DatePipe,
    MatButtonModule,
    MatDatepickerModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatSlideToggleModule,
    MatTooltipModule,
  ],
  providers: [AgendaLive],
  templateUrl: './agenda-page.html',
  styleUrl: './agenda-page.css',
})
export class AgendaPage {
  protected readonly live = inject(AgendaLive);
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly today = toIsoDate(new Date());
  /** `/panel?fecha=2026-12-11` abre la agenda en ese día (por ejemplo, desde una cita que hay que cancelar). */
  readonly fecha = input<string>();
  protected readonly date = linkedSignal(() => {
    const requested = this.fecha();
    return requested && /^\d{4}-\d{2}-\d{2}$/.test(requested) ? requested : this.today;
  });
  protected readonly dateAsDate = computed(() => fromIsoDate(this.date()));
  protected readonly showCancelled = signal(false);
  protected readonly selectedId = signal<string | null>(null);
  protected readonly acting = signal(false);
  protected readonly actionError = signal<string | null>(null);

  // El interceptor agrega el token; si la API responde 401, él mismo cierra la sesión y lleva al login.
  protected readonly day = httpResource<PanelDay>(() => ({
    url: '/api/panel/agenda',
    params: { date: this.date() },
  }));

  /** Se actualiza cada minuto, para mover la línea de la hora actual. */
  private readonly clock = signal(Date.now());

  protected readonly range = computed(() =>
    this.day.hasValue()
      ? visibleRange(this.day.value().employees, this.day.value().appointments)
      : null,
  );
  protected readonly boardHeight = computed(() => {
    const range = this.range();
    return range ? (range.end - range.start) * PixelsPerMinute : 0;
  });
  protected readonly hours = computed(() => {
    const range = this.range();
    return range
      ? hourMarks(range).map((minutes) => ({
          minutes,
          top: (minutes - range.start) * PixelsPerMinute,
        }))
      : [];
  });

  /** Los números del día. Las canceladas no cuentan como citas. */
  protected readonly stats = computed(() => {
    const appointments = this.day.hasValue() ? this.day.value().appointments : [];
    const count = (status: string) => appointments.filter((a) => a.status === status).length;
    return {
      total: appointments.length - count('Cancelled'),
      confirmed: count('Confirmed'),
      attended: count('Attended'),
      cancelled: count('Cancelled'),
    };
  });

  /** Una columna por empleado, con su horario de ese día y sus citas ya ubicadas. */
  protected readonly columns = computed(() => {
    const range = this.range();
    if (!range || !this.day.hasValue()) return [];
    const { employees, appointments } = this.day.value();

    return employees.map((employee) => {
      const mine = appointments.filter(
        (a) => a.employeeId === employee.id && (this.showCancelled() || a.status !== 'Cancelled'),
      );
      const blocks: Block[] = mine.map((appointment) => {
        const start = minutesOfDateTime(appointment.start);
        const end = minutesOfDateTime(appointment.end) || 24 * 60;
        const { top, height } = placement(start, end, range.start);
        // Un píxel de aire arriba y abajo, para que dos citas seguidas no se vean pegadas.
        return { appointment, top: top + 1, height: height - 2, compact: end - start <= 15 };
      });
      const working = employee.workingIntervals.map((interval) =>
        placement(minutesOfTime(interval.start), minutesOfTime(interval.end), range.start),
      );
      const first = employee.workingIntervals.at(0);
      const last = employee.workingIntervals.at(-1);

      return {
        employee,
        initials: initials(employee.name),
        hours: first && last ? { start: first.start, end: last.end } : null,
        count: mine.filter((a) => a.status !== 'Cancelled').length,
        working,
        blocks,
      };
    });
  });

  /** Dónde va la línea de la hora actual; null si no se está mirando el día de hoy del negocio. */
  protected readonly nowLine = computed(() => {
    const range = this.range();
    if (!range || !this.day.hasValue()) return null;
    const now = businessNow(this.clock(), offsetMinutes(this.day.value().now));
    if (now.date !== this.date() || now.minutes < range.start || now.minutes > range.end)
      return null;
    return (now.minutes - range.start) * PixelsPerMinute;
  });

  protected readonly selected = computed(() => {
    const id = this.selectedId();
    return this.day.hasValue()
      ? (this.day.value().appointments.find((a) => a.id === id) ?? null)
      : null;
  });

  protected readonly offsetOf = offsetOf;
  protected readonly statusLabel = statusLabel;

  constructor() {
    this.live.connect({
      // Solo se vuelve a pedir la agenda si el aviso es del día que se está mirando.
      agendaChanged: (date) => {
        if (date === this.date()) this.day.reload();
      },
      reconnected: () => this.day.reload(),
    });

    const timer = setInterval(() => this.clock.set(Date.now()), 60_000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  /** "540" → "9:00 a. m.", para las marcas de la izquierda. */
  protected hourLabel(minutes: number): string {
    const hour = Math.floor(minutes / 60) % 24;
    const display = hour % 12 === 0 ? 12 : hour % 12;
    return `${display} ${hour < 12 ? 'a. m.' : 'p. m.'}`;
  }

  /** "09:00:00" → "9:00". */
  protected shortTime(time: string): string {
    const [hours, minutes] = time.split(':');
    return `${Number(hours)}:${minutes}`;
  }

  protected moveDays(days: number): void {
    this.date.update((date) => addDays(date, days));
    this.selectedId.set(null);
  }

  protected goToDate(date: Date | null): void {
    if (!date) return;
    this.date.set(toIsoDate(date));
    this.selectedId.set(null);
  }

  protected goToToday(): void {
    this.date.set(this.today);
    this.selectedId.set(null);
  }

  protected select(appointment: PanelAppointment): void {
    this.selectedId.set(appointment.id === this.selectedId() ? null : appointment.id);
    this.actionError.set(null);
  }

  /**
   * Si la cita ya empezó: atendida y no asistió solo se aceptan desde la hora de inicio. Es la regla de la entidad; aquí
   * solo sirve para no ofrecer un botón que la API va a rechazar. `Date.parse` respeta el desfase que trae la hora.
   */
  protected hasStarted(appointment: PanelAppointment): boolean {
    return Date.parse(appointment.start) <= this.clock();
  }

  protected async changeStatus(appointment: PanelAppointment, action: StatusAction): Promise<void> {
    if (action === 'cancel') {
      const confirmed = await firstValueFrom(
        this.dialog
          .open(CancelDialog, { data: { customerName: appointment.customerName } })
          .afterClosed(),
      );
      if (!confirmed) return;
    }

    this.acting.set(true);
    this.actionError.set(null);
    try {
      await firstValueFrom(
        this.http.post(`/api/panel/appointments/${appointment.id}/${action}`, null),
      );
      this.day.reload();
      this.snackBar.open(ActionDone[action], undefined, { duration: 4000 });
    } catch (error) {
      this.actionError.set(errorMessage(error));
    } finally {
      this.acting.set(false);
    }
  }
}
