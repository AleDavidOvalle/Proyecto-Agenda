import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../core/problem-details';

/**
 * "¿Olvidaste tu contraseña?": pide el correo y la API envía el link (D-29). La página dice lo mismo exista o no el
 * usuario, porque la API tampoco lo dice.
 */
@Component({
  selector: 'app-recover-password-page',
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
        @if (sentTo(); as email) {
          <span class="mark"><mat-icon>mark_email_read</mat-icon></span>
          <p class="eyebrow">Panel del negocio</p>
          <h1 class="display title">Revisa tu correo</h1>
          <mat-card-content>
            <p role="status">
              Si <strong>{{ email }}</strong> es de un usuario del panel, en un momento le llega un
              link para elegir otra contraseña. Vence en 30 minutos.
            </p>
            <p>¿No llega? Revisa el correo no deseado o espera un par de minutos y pide otro.</p>
          </mat-card-content>
        } @else {
          <span class="mark"><mat-icon>lock_reset</mat-icon></span>
          <p class="eyebrow">Panel del negocio</p>
          <h1 class="display title">Recupera tu contraseña</h1>
          <mat-card-content>
            <p>Escribe el correo con el que inicias sesión y te enviamos un link.</p>
            @if (error(); as message) {
              <p class="message error" role="alert"><mat-icon>error</mat-icon> {{ message }}</p>
            }
            <form [formGroup]="form" (ngSubmit)="send()" class="form">
              <mat-form-field appearance="outline">
                <mat-label>Correo</mat-label>
                <input matInput type="email" formControlName="email" autocomplete="username" />
                <mat-error>Escribe un correo válido.</mat-error>
              </mat-form-field>
              <button mat-flat-button type="submit" [disabled]="sending()">
                {{ sending() ? 'Enviando…' : 'Enviar el link' }}
              </button>
            </form>
          </mat-card-content>
        }
        <a mat-button routerLink="/panel/login" class="back">Volver a iniciar sesión</a>
      </mat-card>
    </main>
  `,
  styleUrl: './login-page.css',
})
export class RecoverPasswordPage {
  private readonly http = inject(HttpClient);

  protected readonly sending = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly sentTo = signal<string | null>(null);
  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, Validators.email]],
  });

  protected async send(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.sending.set(true);
    this.error.set(null);
    try {
      const { email } = this.form.getRawValue();
      await firstValueFrom(this.http.post('/api/auth/password-reset-request', { email }));
      this.sentTo.set(email);
    } catch (error) {
      this.error.set(errorMessage(error));
    } finally {
      this.sending.set(false);
    }
  }
}
