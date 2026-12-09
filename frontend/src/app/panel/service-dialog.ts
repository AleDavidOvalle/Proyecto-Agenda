import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { AdminService, SaveService } from '../core/api-models';
import { durationLabel } from './durations';

/** Crear o editar un servicio. Devuelve lo que hay que guardar; las reglas las vuelve a revisar la API. */
@Component({
  selector: 'app-service-dialog',
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    ReactiveFormsModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ data ? 'Editar servicio' : 'Nuevo servicio' }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="fields">
        <mat-form-field appearance="outline">
          <mat-label>Nombre</mat-label>
          <input matInput formControlName="name" cdkFocusInitial />
          <mat-error>Escribe el nombre del servicio.</mat-error>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Duración</mat-label>
          <mat-select formControlName="durationMinutes">
            @for (minutes of durations; track minutes) {
              <mat-option [value]="minutes">{{ durationLabel(minutes) }}</mat-option>
            }
          </mat-select>
          <mat-hint>Los turnos van cada 15 minutos.</mat-hint>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Precio</mat-label>
          <span matTextPrefix>$&nbsp;</span>
          <input matInput type="number" min="0" step="1000" formControlName="price" />
          <mat-error>Escribe un precio de 0 o más.</mat-error>
        </mat-form-field>
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Cancelar</button>
        <button mat-flat-button type="submit">Guardar</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    .fields {
      display: flex;
      flex-direction: column;
      gap: 4px;
      min-width: min(380px, 80vw);
      padding-top: 8px;
    }
  `,
})
export class ServiceDialog {
  protected readonly data = inject<AdminService | null>(MAT_DIALOG_DATA);
  private readonly dialog = inject<MatDialogRef<ServiceDialog, SaveService>>(MatDialogRef);

  /** De 15 minutos a 4 horas, en bloques de 15 (D-05). */
  protected readonly durations = Array.from({ length: 16 }, (_, i) => (i + 1) * 15);
  protected readonly durationLabel = durationLabel;

  protected readonly form = inject(NonNullableFormBuilder).group({
    name: [this.data?.name ?? '', [Validators.required, Validators.pattern(/\S/)]],
    durationMinutes: [this.data?.durationMinutes ?? 30, Validators.required],
    price: [this.data?.price ?? 0, [Validators.required, Validators.min(0)]],
  });

  protected save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.dialog.close(this.form.getRawValue());
  }
}
