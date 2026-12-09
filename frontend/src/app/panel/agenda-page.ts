import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTableModule } from '@angular/material/table';
import { Router } from '@angular/router';
import { PanelAppointment } from '../core/api-models';
import { statusLabel } from '../core/appointment-status';
import { AuthSession } from '../core/auth/auth-session';
import { addDays, fromIsoDate, offsetOf, toIsoDate } from '../core/business-time';
import { AgendaLive } from '../core/realtime/agenda-live';

@Component({
  selector: 'app-agenda-page',
  imports: [
    DatePipe,
    MatButtonModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatTableModule,
  ],
  providers: [AgendaLive],
  templateUrl: './agenda-page.html',
  styleUrl: './agenda-page.css',
})
export class AgendaPage {
  protected readonly session = inject(AuthSession);
  protected readonly live = inject(AgendaLive);
  private readonly router = inject(Router);

  protected readonly today = toIsoDate(new Date());
  protected readonly date = signal(this.today);
  protected readonly dateAsDate = computed(() => fromIsoDate(this.date()));

  // El interceptor agrega el token; si la API responde 401, él mismo cierra la sesión y lleva al login.
  protected readonly appointments = httpResource<PanelAppointment[]>(() => ({
    url: '/api/panel/appointments',
    params: { date: this.date() },
  }));

  protected readonly activeCount = computed(() =>
    this.appointments.hasValue()
      ? this.appointments.value().filter((a) => a.status !== 'Cancelled').length
      : 0,
  );

  protected readonly columns = ['time', 'customer', 'service', 'employee', 'status'];
  protected readonly offsetOf = offsetOf;
  protected readonly statusLabel = statusLabel;

  constructor() {
    this.live.connect({
      // Solo se vuelve a pedir la agenda si el aviso es del día que se está mirando.
      agendaChanged: (date) => {
        if (date === this.date()) this.appointments.reload();
      },
      reconnected: () => this.appointments.reload(),
    });
  }

  protected moveDays(days: number): void {
    this.date.update((date) => addDays(date, days));
  }

  protected goToDate(date: Date | null): void {
    if (date) this.date.set(toIsoDate(date));
  }

  protected logout(): void {
    this.session.logout();
    void this.router.navigate(['/panel/login']);
  }
}
