import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../core/problem-details';
import { MinimumPasswordLength } from './user-dialog';

/**
 * La página del link del correo: /panel/restablecer?codigo=… (D-29). Abrir el link no cambia nada; la contraseña se
 * cambia con un POST, y después se inicia sesión con la nueva.
 */
@Component({
  selector: 'app-reset-password-page',
  imports: [
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    ReactiveFormsModule,
    RouterLink,
  ],
  template: `
    <main class="page">
      <mat-card appearance="outlined" class="card">
        @if (invalidLink(); as message) {
          <span class="mark"><mat-icon>link_off</mat-icon></span>
          <p class="eyebrow">Panel del negocio</p>
          <h1 class="display title">El link no funciona</h1>
          <mat-card-content>
            <p role="alert">{{ message }}</p>
          </mat-card-content>
          <a mat-flat-button routerLink="/panel/recuperar" class="back">Pedir otro link</a>
        } @else {
          <span class="mark"><mat-icon>lock_reset</mat-icon></span>
          <p class="eyebrow">Panel del negocio</p>
          <h1 class="display title">Elige una contraseña nueva</h1>
          <mat-card-content>
            <p>Las sesiones que tengas abiertas con la anterior se cierran.</p>
            @if (error(); as message) {
              <p class="message error" role="alert"><mat-icon>error</mat-icon> {{ message }}</p>
            }
            <form [formGroup]="form" (ngSubmit)="save()" class="form">
              <mat-form-field appearance="outline">
                <mat-label>Contraseña nueva</mat-label>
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
                <mat-hint>Mínimo {{ minimum }} caracteres.</mat-hint>
                <mat-error>Mínimo {{ minimum }} caracteres.</mat-error>
              </mat-form-field>
              <button mat-flat-button type="submit" [disabled]="saving()">
                {{ saving() ? 'Cambiando…' : 'Cambiar contraseña' }}
              </button>
            </form>
          </mat-card-content>
        }
      </mat-card>
    </main>
  `,
  styleUrl: './login-page.css',
})
export class ResetPasswordPage {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly code = inject(ActivatedRoute).snapshot.queryParamMap.get('codigo');

  protected readonly minimum = MinimumPasswordLength;
  protected readonly showPassword = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly invalidLink = signal(
    this.code ? null : 'El link está incompleto. Cópialo tal como llegó en el correo, o pide otro.',
  );
  protected readonly form = inject(NonNullableFormBuilder).group({
    password: ['', [Validators.required, Validators.minLength(MinimumPasswordLength)]],
  });

  protected async save(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.error.set(null);
    try {
      const newPassword = this.form.getRawValue().password;
      await firstValueFrom(
        this.http.post('/api/auth/password-reset', { code: this.code, newPassword }),
      );
      await this.router.navigate(['/panel/login'], { queryParams: { clave: 'nueva' } });
    } catch (error) {
      // Con 404 el link venció o ya se usó: no sirve reintentar, hay que pedir otro.
      const gone = error instanceof HttpErrorResponse && error.status === 404;
      (gone ? this.invalidLink : this.error).set(errorMessage(error));
    } finally {
      this.saving.set(false);
    }
  }
}
