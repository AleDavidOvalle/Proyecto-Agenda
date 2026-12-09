import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';

/** Confirma que el negocio quiere cancelar una cita: no se puede deshacer y al cliente le llega un correo (D-20). */
@Component({
  selector: 'app-cancel-dialog',
  imports: [MatButtonModule, MatDialogModule],
  template: `
    <h2 mat-dialog-title>¿Cancelar la cita de {{ data.customerName }}?</h2>
    <mat-dialog-content>
      <p>
        El turno vuelve a quedar libre y le enviamos un correo al cliente para avisarle. No se puede
        deshacer.
      </p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button [mat-dialog-close]="false">No, dejarla</button>
      <button mat-flat-button class="danger" [mat-dialog-close]="true">Sí, cancelar la cita</button>
    </mat-dialog-actions>
  `,
  styles: `
    .danger {
      --mat-button-filled-container-color: var(--mat-sys-error);
      --mat-button-filled-label-text-color: var(--mat-sys-on-error);
    }
  `,
})
export class CancelDialog {
  protected readonly data = inject<{ customerName: string }>(MAT_DIALOG_DATA);
}
