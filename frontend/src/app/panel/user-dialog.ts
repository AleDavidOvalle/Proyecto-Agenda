import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { AdminUser, SaveUser } from '../core/api-models';
import { PanelRole, roleLabel } from '../core/auth/auth-session';

/** Lo mismo que exige la API (D-26); aquí solo sirve para avisar antes de enviar. */
export const MinimumPasswordLength = 8;

/**
 * Crear o editar un usuario del panel. Al crearlo se escribe la contraseña inicial, que el dueño le pasa a la persona;
 * al editarlo, no (se cambia con "Cambiar contraseña"). Nadie puede cambiarse el rol a sí mismo.
 */
@Component({
  selector: 'app-user-dialog',
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    ReactiveFormsModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ data ? 'Editar usuario' : 'Nuevo usuario' }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="fields">
        <mat-form-field appearance="outline">
          <mat-label>Nombre</mat-label>
          <input matInput formControlName="name" cdkFocusInitial />
          <mat-error>Escribe el nombre.</mat-error>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Correo</mat-label>
          <input matInput type="email" formControlName="email" autocomplete="off" />
          <mat-hint>Con este correo inicia sesión.</mat-hint>
          <mat-error>Escribe un correo válido.</mat-error>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Rol</mat-label>
          <mat-select formControlName="role">
            @for (role of roles; track role) {
              <mat-option [value]="role">{{ roleLabel(role) }}</mat-option>
            }
          </mat-select>
          <mat-hint>
            {{
              data?.isYou ? 'No puedes cambiar tu propio rol.' : 'El personal solo usa la agenda.'
            }}
          </mat-hint>
        </mat-form-field>
        @if (!data) {
          <mat-form-field appearance="outline">
            <mat-label>Contraseña inicial</mat-label>
            <input
              matInput
              [type]="showPassword() ? 'text' : 'password'"
              formControlName="password"
              autocomplete="new-password"
            />
            <button
              mat-icon-button
              matSuffix
              type="button"
              (click)="showPassword.set(!showPassword())"
              [attr.aria-label]="showPassword() ? 'Ocultar contraseña' : 'Mostrar contraseña'"
            >
              <mat-icon>{{ showPassword() ? 'visibility_off' : 'visibility' }}</mat-icon>
            </button>
            <mat-hint>Pásasela a la persona. Mínimo {{ minimum }} caracteres.</mat-hint>
            <mat-error>Mínimo {{ minimum }} caracteres.</mat-error>
          </mat-form-field>
        }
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
      gap: 8px;
      min-width: min(400px, 80vw);
      padding-top: 8px;
    }
  `,
})
export class UserDialog {
  protected readonly data = inject<AdminUser | null>(MAT_DIALOG_DATA);
  private readonly dialog = inject<MatDialogRef<UserDialog, SaveUser>>(MatDialogRef);

  protected readonly roles: PanelRole[] = ['Staff', 'Owner'];
  protected readonly roleLabel = roleLabel;
  protected readonly minimum = MinimumPasswordLength;
  protected readonly showPassword = signal(false);

  protected readonly form = inject(NonNullableFormBuilder).group({
    name: [this.data?.name ?? '', [Validators.required, Validators.pattern(/\S/)]],
    email: [this.data?.email ?? '', [Validators.required, Validators.email]],
    role: [{ value: this.data?.role ?? ('Staff' as PanelRole), disabled: !!this.data?.isYou }],
    password: [
      '',
      this.data ? [] : [Validators.required, Validators.minLength(MinimumPasswordLength)],
    ],
  });

  protected save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    // getRawValue incluye el rol aunque esté desactivado: la API lo compara con el actual.
    const { password, ...user } = this.form.getRawValue();
    this.dialog.close(this.data ? user : { ...user, password });
  }
}
