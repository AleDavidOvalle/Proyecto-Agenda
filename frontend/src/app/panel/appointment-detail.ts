import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, input, linkedSignal, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { PanelAppointment } from '../core/api-models';
import { changeLabel, statusLabel } from '../core/appointment-status';
import { offsetOf } from '../core/business-time';
import { errorMessage } from '../core/problem-details';
import { CancelDialog } from './cancel-dialog';

/** Lo que el negocio puede hacer con una cita confirmada (D-20), y el aviso que se muestra después. */
type StatusAction = 'attended' | 'no-show' | 'cancel';

const ActionDone: Record<StatusAction, string> = {
  attended: 'Cita marcada como atendida.',
  'no-show': 'Cita marcada como "no asistió".',
  cancel: 'Cita cancelada. Le enviamos un correo al cliente.',
};

/**
 * El detalle de la cita elegida en la agenda (de día o de semana): los datos del cliente, los cambios de estado (D-20)
 * y el historial de quién hizo cada uno (D-24). Después de un cambio avisa con `changed`, para que la agenda se vuelva a
 * pedir y el historial llegue con el cambio nuevo.
 */
@Component({
  selector: 'app-appointment-detail',
  imports: [DatePipe, MatButtonModule, MatIconModule],
  host: { class: 'detail surface-card', 'aria-label': 'Detalle de la cita', role: 'complementary' },
  templateUrl: './appointment-detail.html',
  styleUrl: './appointment-detail.css',
})
export class AppointmentDetail {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  readonly appointment = input.required<PanelAppointment>();
  /** La hora actual (ms), para saber si la cita ya empezó. */
  readonly now = input.required<number>();
  readonly closed = output<void>();
  readonly changed = output<void>();

  protected readonly acting = signal(false);
  /** El error de la última acción; se borra al elegir otra cita. */
  protected readonly actionError = linkedSignal<string, string | null>({
    source: () => this.appointment().id,
    computation: () => null,
  });

  protected readonly offsetOf = offsetOf;
  protected readonly statusLabel = statusLabel;
  protected readonly changeLabel = changeLabel;

  /**
   * Si la cita ya empezó: atendida y no asistió solo se aceptan desde la hora de inicio. Es la regla de la entidad; aquí
   * solo sirve para no ofrecer un botón que la API va a rechazar. `Date.parse` respeta el desfase que trae la hora.
   */
  protected hasStarted(appointment: PanelAppointment): boolean {
    return Date.parse(appointment.start) <= this.now();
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
      this.changed.emit();
      this.snackBar.open(ActionDone[action], undefined, { duration: 4000 });
    } catch (error) {
      this.actionError.set(errorMessage(error));
    } finally {
      this.acting.set(false);
    }
  }
}
