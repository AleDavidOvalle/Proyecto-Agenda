import { DatePipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { Component, inject, input, linkedSignal, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { firstValueFrom, Observable } from 'rxjs';
import { AppointmentInTheWay, EmployeeSchedule } from '../core/api-models';
import { fromIsoDate, toIsoDate } from '../core/business-time';
import { appointmentsInTheWay, errorMessage } from '../core/problem-details';
import { ProblemBanner } from './problem-banner';
import { DayForm, defaultBreak, TimeOptions, timeLabel, toCommand, toWeek } from './schedule-form';

/**
 * El horario semanal de un empleado y sus días libres (D-21). La semana se edita completa y se guarda de una vez; los
 * días libres se agregan y se quitan de a uno. Si un cambio deja citas por fuera, la API las lista (409).
 */
@Component({
  selector: 'app-schedule-page',
  imports: [
    DatePipe,
    MatButtonModule,
    MatCheckboxModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatTooltipModule,
    ProblemBanner,
    RouterLink,
  ],
  templateUrl: './schedule-page.html',
  styleUrl: './schedule-page.css',
})
export class SchedulePage {
  private readonly http = inject(HttpClient);
  private readonly snackBar = inject(MatSnackBar);

  /** El id del empleado, de la ruta /panel/empleados/:id/horario. */
  readonly id = input.required<string>();

  protected readonly schedule = httpResource<EmployeeSchedule>(
    () => `/api/panel/employees/${this.id()}/schedule`,
  );
  /** Si la semana tiene cambios sin guardar. */
  protected readonly changed = signal(false);
  /**
   * La semana que se está editando. Vuelve a lo guardado cada vez que llega el horario, salvo que tenga cambios sin
   * guardar: agregar un día libre recarga el horario y no debe borrar lo que se estaba editando.
   */
  protected readonly week = linkedSignal<EmployeeSchedule | undefined, DayForm[]>({
    source: () => (this.schedule.hasValue() ? this.schedule.value() : undefined),
    computation: (schedule, previous) => {
      if (previous && untracked(this.changed)) return previous.value;
      return schedule ? toWeek(schedule) : [];
    },
  });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly inTheWay = signal<AppointmentInTheWay[]>([]);
  protected readonly newDayOff = signal<Date | null>(null);

  protected readonly today = new Date();
  protected readonly timeOptions = TimeOptions;
  protected readonly timeLabel = timeLabel;
  protected readonly fromIsoDate = fromIsoDate;

  /** Cambia un día de la semana sin mutar el anterior, para que la vista se entere. */
  protected update(day: DayForm, change: Partial<DayForm>): void {
    this.week.update((week) => week.map((d) => (d.day === day.day ? { ...d, ...change } : d)));
    this.changed.set(true);
  }

  protected addBreak(day: DayForm): void {
    this.update(day, { breaks: [...day.breaks, defaultBreak(day)] });
  }

  protected updateBreak(
    day: DayForm,
    index: number,
    change: Partial<DayForm['breaks'][number]>,
  ): void {
    this.update(day, { breaks: day.breaks.map((b, i) => (i === index ? { ...b, ...change } : b)) });
  }

  protected removeBreak(day: DayForm, index: number): void {
    this.update(day, { breaks: day.breaks.filter((_, i) => i !== index) });
  }

  protected discard(): void {
    if (this.schedule.hasValue()) this.week.set(toWeek(this.schedule.value()));
    this.changed.set(false);
    this.error.set(null);
  }

  protected async save(): Promise<void> {
    await this.run(
      // Con la versión del último horario que llegó (D-27). Agregar un día libre también la cambia, pero la página
      // recarga el horario después, así que aquí ya está la nueva.
      this.http.put(`/api/panel/employees/${this.id()}/schedule`, {
        ...toCommand(this.week()),
        version: this.schedule.value()?.version,
      }),
      'Horario guardado.',
      () => this.changed.set(false), // Ya no hay cambios pendientes: la semana toma lo guardado al recargar.
    );
  }

  protected async addDayOff(): Promise<void> {
    const date = this.newDayOff();
    if (!date) return;
    await this.run(
      this.http.post(`/api/panel/employees/${this.id()}/days-off/${toIsoDate(date)}`, null),
      'Día libre agregado.',
      () => this.newDayOff.set(null),
    );
  }

  protected async removeDayOff(isoDate: string): Promise<void> {
    await this.run(
      this.http.delete(`/api/panel/employees/${this.id()}/days-off/${isoDate}`),
      'Día libre quitado.',
      () => undefined,
    );
  }

  /**
   * Envía el cambio y, si se guardó, corre `saved` y recarga el horario. Si la API lo rechaza, lo editado se queda
   * como estaba, para corregirlo.
   */
  private async run(request: Observable<unknown>, done: string, saved: () => void): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.inTheWay.set([]);
    try {
      await firstValueFrom(request);
      saved();
      this.schedule.reload();
      this.snackBar.open(done, undefined, { duration: 4000 });
    } catch (error) {
      this.error.set(errorMessage(error));
      this.inTheWay.set(appointmentsInTheWay(error));
    } finally {
      this.busy.set(false);
    }
  }
}
