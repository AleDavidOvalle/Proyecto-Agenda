import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSnackBar } from '@angular/material/snack-bar';
import { AuthSession } from '../core/auth/auth-session';
import { errorMessage } from '../core/problem-details';
import { ProblemBanner } from './problem-banner';
import { MinimumPasswordLength } from './user-dialog';

/**
 * Cada persona cambia su propia contraseña (D-28). A diferencia de los demás diálogos, este envía el cambio él mismo:
 * si la contraseña actual no es correcta, se corrige aquí sin volver a escribir todo. Devuelve true si la cambió.
 */
@Component({
  selector: 'app-own-password-dialog',
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    ProblemBanner,
    ReactiveFormsModule,
  ],
  template: `
    <h2 mat-dialog-title>Cambiar mi contraseña</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content class="fields">
        <p>Si tienes la sesión abierta en otro equipo, allá se cierra. Aquí sigues dentro.</p>
        @if (error(); as message) {
          <app-problem-banner [message]="message" />
        }
        <mat-form-field appearance="outline">
          <mat-label>Contraseña actual</mat-label>
          <input
            matInput
            type="password"
            formControlName="current"
            autocomplete="current-password"
            cdkFocusInitial
          />
          <mat-error>Escribe tu contraseña actual.</mat-error>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Contraseña nueva</mat-label>
          <input
            matInput
            [type]="showPassword() ? 'text' : 'password'"
            formControlName="next"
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
          <mat-hint>Mínimo {{ minimum }} caracteres.</mat-hint>
          <mat-error>Mínimo {{ minimum }} caracteres.</mat-error>
        </mat-form-field>
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close [disabled]="saving()">Cancelar</button>
        <button mat-flat-button type="submit" [disabled]="saving()">
          {{ saving() ? 'Cambiando…' : 'Cambiar' }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    .fields {
      display: flex;
      flex-direction: column;
      gap: 8px;
      min-width: min(400px, 80vw);
    }

    p {
      margin: 0 0 8px;
      color: var(--mat-sys-on-surface-variant);
    }
  `,
})
export class OwnPasswordDialog {
  private readonly session = inject(AuthSession);
  private readonly snackBar = inject(MatSnackBar);
  private readonly dialog = inject<MatDialogRef<OwnPasswordDialog, boolean>>(MatDialogRef);

  protected readonly minimum = MinimumPasswordLength;
  protected readonly showPassword = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = inject(NonNullableFormBuilder).group({
    current: ['', Validators.required],
    next: ['', [Validators.required, Validators.minLength(MinimumPasswordLength)]],
  });

  protected async save(): Promise<void> {
    if (this.saving()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.setSaving(true);
    this.error.set(null);
    try {
      const { current, next } = this.form.getRawValue();
      await this.session.changePassword(current, next);
      this.snackBar.open('Cambiaste tu contraseña.', undefined, { duration: 4000 });
      this.dialog.close(true);
    } catch (error) {
      this.error.set(errorMessage(error));
    } finally {
      this.setSaving(false);
    }
  }

  /** Mientras se envía no se puede cerrar con Escape ni por fuera: parecería que se canceló. */
  private setSaving(saving: boolean): void {
    this.saving.set(saving);
    this.dialog.disableClose = saving;
  }
}
