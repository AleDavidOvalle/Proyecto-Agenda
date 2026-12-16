import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MinimumPasswordLength } from './user-dialog';

/** El dueño le pone una contraseña nueva a otro usuario (por ejemplo, si la olvidó). Devuelve la contraseña. */
@Component({
  selector: 'app-password-dialog',
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    ReactiveFormsModule,
  ],
  template: `
    <h2 mat-dialog-title>Cambiar contraseña</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="fields">
        <p>
          La contraseña de {{ data.name }} cambia ya. La anterior deja de servir, y si tiene la
          sesión abierta, se cierra.
        </p>
        <mat-form-field appearance="outline">
          <mat-label>Contraseña nueva</mat-label>
          <input
            matInput
            [type]="showPassword() ? 'text' : 'password'"
            formControlName="password"
            autocomplete="new-password"
            cdkFocusInitial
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
          <mat-error>Mínimo {{ minimum }} caracteres.</mat-error>
        </mat-form-field>
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Cancelar</button>
        <button mat-flat-button type="submit">Cambiar</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    .fields {
      min-width: min(400px, 80vw);
    }

    p {
      margin: 0 0 16px;
      color: var(--mat-sys-on-surface-variant);
    }
  `,
})
export class PasswordDialog {
  protected readonly data = inject<{ name: string }>(MAT_DIALOG_DATA);
  private readonly dialog = inject<MatDialogRef<PasswordDialog, string>>(MatDialogRef);

  protected readonly minimum = MinimumPasswordLength;
  protected readonly showPassword = signal(false);
  protected readonly form = inject(NonNullableFormBuilder).group({
    password: ['', [Validators.required, Validators.minLength(MinimumPasswordLength)]],
  });

  protected save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.dialog.close(this.form.getRawValue().password);
  }
}
