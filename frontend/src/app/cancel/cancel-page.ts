import { DatePipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Appointment } from '../core/api-models';
import { statusLabel } from '../core/appointment-status';
import { offsetOf } from '../core/business-time';
import { errorMessage } from '../core/problem-details';

/**
 * La página del link del correo: /cancelar?cita=…&codigo=… (D-15). Primero muestra la cita y pide confirmar; la
 * cancelación es un POST aparte, porque los programas de correo abren los links solos para revisarlos.
 */
@Component({
  selector: 'app-cancel-page',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './cancel-page.html',
  styleUrl: './cancel-page.css',
})
export class CancelPage {
  private readonly http = inject(HttpClient);
  private readonly query = inject(ActivatedRoute).snapshot.queryParamMap;
  private readonly id = this.query.get('cita');
  private readonly code = this.query.get('codigo') ?? '';

  protected readonly appointment = httpResource<Appointment>(() =>
    this.id ? { url: `/api/appointments/${this.id}`, params: { code: this.code } } : undefined,
  );
  protected readonly loadError = computed(() => {
    if (!this.id) return 'El link para cancelar no es válido.';
    const error = this.appointment.error();
    return error ? errorMessage(error) : null;
  });

  protected readonly cancelling = signal(false);
  protected readonly cancelError = signal<string | null>(null);
  protected readonly cancelled = signal(false);

  protected readonly offsetOf = offsetOf;
  protected readonly statusLabel = statusLabel;

  protected async cancel(): Promise<void> {
    this.cancelling.set(true);
    this.cancelError.set(null);
    try {
      await firstValueFrom(
        this.http.post(`/api/appointments/${this.id}/cancel`, { code: this.code }),
      );
      this.cancelled.set(true);
    } catch (error) {
      // Por ejemplo: "Solo puedes cancelar hasta 2 horas antes de la cita."
      this.cancelError.set(errorMessage(error));
    } finally {
      this.cancelling.set(false);
    }
  }
}
