import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { AdminEmployee, AdminService, SaveEmployee } from '../core/api-models';

export interface EmployeeDialogData {
  employee: AdminEmployee | null;
  services: AdminService[];
}

/** Crear o editar un empleado: su nombre y los servicios que presta. */
@Component({
  selector: 'app-employee-dialog',
  imports: [
    MatButtonModule,
    MatCheckboxModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    ReactiveFormsModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ data.employee ? 'Editar empleado' : 'Nuevo empleado' }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="fields">
        <mat-form-field appearance="outline">
          <mat-label>Nombre</mat-label>
          <input matInput formControlName="name" cdkFocusInitial />
          <mat-error>Escribe el nombre del empleado.</mat-error>
        </mat-form-field>
        <fieldset class="services">
          <legend>Servicios que presta</legend>
          @for (service of data.services; track service.id) {
            <mat-checkbox
              [checked]="chosen.has(service.id)"
              (change)="toggle(service.id, $event.checked)"
            >
              {{ service.name }}
              @if (!service.isActive) {
                <span class="inactive">(inactivo)</span>
              }
            </mat-checkbox>
          } @empty {
            <p class="hint">Todavía no hay servicios. Créalos en la sección Servicios.</p>
          }
        </fieldset>
        <p class="hint">El horario de trabajo se configura aparte.</p>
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

    .services {
      display: flex;
      flex-direction: column;
      margin: 0;
      padding: 0;
      border: 0;
    }

    legend {
      margin-bottom: 4px;
      font: var(--mat-sys-title-small);
    }

    .inactive,
    .hint {
      color: var(--mat-sys-on-surface-variant);
    }

    .hint {
      margin: 8px 0 0;
      font: var(--mat-sys-body-small);
    }
  `,
})
export class EmployeeDialog {
  protected readonly data = inject<EmployeeDialogData>(MAT_DIALOG_DATA);
  private readonly dialog = inject<MatDialogRef<EmployeeDialog, SaveEmployee>>(MatDialogRef);

  protected readonly chosen = new Set(this.data.employee?.serviceIds ?? []);
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: [this.data.employee?.name ?? '', [Validators.required, Validators.pattern(/\S/)]],
  });

  protected toggle(serviceId: string, checked: boolean): void {
    if (checked) this.chosen.add(serviceId);
    else this.chosen.delete(serviceId);
  }

  protected save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    // Se envían en el orden de la lista, no en el orden en que se marcaron.
    const serviceIds = this.data.services.map((s) => s.id).filter((id) => this.chosen.has(id));
    this.dialog.close({ name: this.form.getRawValue().name, serviceIds });
  }
}
