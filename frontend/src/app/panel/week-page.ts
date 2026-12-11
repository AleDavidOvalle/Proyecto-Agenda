import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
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
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { PanelAppointment, PanelWeek } from '../core/api-models';
import { addDays, fromIsoDate, offsetOf, toIsoDate } from '../core/business-time';
import { AgendaLive } from '../core/realtime/agenda-live';
import {
  businessNow,
  dateOfDateTime,
  hourLabel,
  hourMarks,
  initials,
  minutesOfDateTime,
  minutesOfTime,
  offsetMinutes,
  PixelsPerMinute,
  placement,
  shortTime,
  visibleRange,
} from './agenda-layout';
import { AppointmentDetail } from './appointment-detail';
import { LiveBadge } from './live-badge';
import { ViewSwitch } from './view-switch';

/** Un bloque ya ubicado en la vista de semana. */
interface Block {
  appointment: PanelAppointment;
  top: number;
  height: number;
  compact: boolean;
  short: boolean;
}

/**
 * La agenda de la semana (D-22): un empleado a la vez, con una columna por día de lunes a domingo. Como la base no deja
 * que un empleado tenga dos citas a la vez, los bloques nunca se pisan.
 */
@Component({
  selector: 'app-week-page',
  imports: [
    AppointmentDetail,
    DatePipe,
    LiveBadge,
    MatButtonModule,
    MatButtonToggleModule,
    MatDatepickerModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatSlideToggleModule,
    MatTooltipModule,
    RouterLink,
    ViewSwitch,
  ],
  providers: [AgendaLive],
  templateUrl: './week-page.html',
  styleUrls: ['./agenda-board.css', './week-page.css'],
})
export class WeekPage {
  protected readonly live = inject(AgendaLive);

  protected readonly today = toIsoDate(new Date());
  /** `/panel/semana?fecha=2026-12-10` abre la semana de ese día. */
  readonly fecha = input<string>();
  /** `&empleado=<id>` abre la semana de ese empleado; si no, la del primero. */
  readonly empleado = input<string>();

  /** Cualquier día de la semana que se está mirando; la API devuelve de su lunes a su domingo. */
  protected readonly date = linkedSignal(() => {
    const requested = this.fecha();
    return requested && /^\d{4}-\d{2}-\d{2}$/.test(requested) ? requested : this.today;
  });
  protected readonly dateAsDate = computed(() => fromIsoDate(this.date()));
  protected readonly employeeId = linkedSignal(() => this.empleado() ?? null);
  protected readonly showCancelled = signal(false);
  protected readonly selectedId = signal<string | null>(null);

  // El interceptor agrega el token; si la API responde 401, él mismo cierra la sesión y lleva al login.
  protected readonly week = httpResource<PanelWeek>(() => ({
    url: '/api/panel/agenda/week',
    params: { date: this.date() },
  }));

  /** Se actualiza cada minuto, para mover la línea de la hora actual. */
  protected readonly clock = signal(Date.now());

  protected readonly employees = computed(() =>
    this.week.hasValue()
      ? this.week.value().employees.map((e) => ({ ...e, initials: initials(e.name) }))
      : [],
  );

  /** El empleado elegido; si no hay ninguno elegido (o ya no está), el primero. */
  protected readonly employee = computed(() => {
    const employees = this.employees();
    return employees.find((e) => e.id === this.employeeId()) ?? employees.at(0) ?? null;
  });

  /** Las citas de la semana del empleado elegido, en todos sus estados. */
  private readonly appointments = computed(() => {
    const employee = this.employee();
    return employee && this.week.hasValue()
      ? this.week.value().appointments.filter((a) => a.employeeId === employee.id)
      : [];
  });

  protected readonly range = computed(() => {
    const employee = this.employee();
    return employee
      ? visibleRange(
          employee.days.flatMap((d) => d.workingIntervals),
          this.appointments(),
        )
      : null;
  });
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

  /** Los números de la semana del empleado. Las canceladas no cuentan como citas. */
  protected readonly stats = computed(() => {
    const appointments = this.appointments();
    const count = (status: string) => appointments.filter((a) => a.status === status).length;
    return {
      total: appointments.length - count('Cancelled'),
      confirmed: count('Confirmed'),
      attended: count('Attended'),
      cancelled: count('Cancelled'),
    };
  });

  /** La hora actual en la zona del negocio, o null mientras no ha llegado la semana. */
  private readonly now = computed(() =>
    this.week.hasValue() ? businessNow(this.clock(), offsetMinutes(this.week.value().now)) : null,
  );

  /** Una columna por día, con el horario del empleado ese día y sus citas ya ubicadas. */
  protected readonly columns = computed(() => {
    const range = this.range();
    const employee = this.employee();
    if (!range || !employee) return [];
    const now = this.now();

    return employee.days.map((day) => {
      const mine = this.appointments().filter(
        (a) =>
          dateOfDateTime(a.start) === day.date &&
          (this.showCancelled() || a.status !== 'Cancelled'),
      );
      const blocks: Block[] = mine.map((appointment) => {
        const start = minutesOfDateTime(appointment.start);
        const end = minutesOfDateTime(appointment.end) || 24 * 60;
        const { top, height } = placement(start, end, range.start);
        // Un píxel de aire arriba y abajo, para que dos citas seguidas no se vean pegadas.
        // Las columnas son angostas: de 15 minutos cabe una línea; de 30, la hora y el cliente, sin el servicio.
        return {
          appointment,
          top: top + 1,
          height: height - 2,
          compact: end - start <= 15,
          short: end - start <= 30,
        };
      });
      const first = day.workingIntervals.at(0);
      const last = day.workingIntervals.at(-1);
      const isToday = now?.date === day.date;

      return {
        date: day.date,
        asDate: fromIsoDate(day.date),
        isToday,
        hours: first && last ? { start: first.start, end: last.end } : null,
        count: mine.filter((a) => a.status !== 'Cancelled').length,
        working: day.workingIntervals.map((interval) =>
          placement(minutesOfTime(interval.start), minutesOfTime(interval.end), range.start),
        ),
        blocks,
        // La línea de la hora actual, solo en la columna de hoy y si cae dentro de las horas que se ven.
        nowLine:
          isToday && now.minutes >= range.start && now.minutes <= range.end
            ? (now.minutes - range.start) * PixelsPerMinute
            : null,
      };
    });
  });

  /** Si la semana que se está mirando es la de hoy (entonces "Hoy" no lleva a ningún lado). */
  protected readonly isThisWeek = computed(
    () =>
      this.week.hasValue() &&
      this.week.value().start <= this.today &&
      this.today <= this.week.value().end,
  );

  protected readonly selected = computed(() => {
    const id = this.selectedId();
    return this.appointments().find((a) => a.id === id) ?? null;
  });

  protected readonly offsetOf = offsetOf;
  protected readonly hourLabel = hourLabel;
  protected readonly shortTime = shortTime;

  constructor() {
    this.live.connect({
      // Solo se vuelve a pedir la semana si el aviso es de uno de sus días.
      agendaChanged: (date) => {
        if (!this.week.hasValue()) return;
        const { start, end } = this.week.value();
        if (start <= date && date <= end) this.week.reload();
      },
      reconnected: () => this.week.reload(),
    });

    const timer = setInterval(() => this.clock.set(Date.now()), 60_000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected chooseEmployee(id: string): void {
    this.employeeId.set(id);
    this.selectedId.set(null);
  }

  protected moveWeeks(weeks: number): void {
    this.date.update((date) => addDays(date, weeks * 7));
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
  }
}
