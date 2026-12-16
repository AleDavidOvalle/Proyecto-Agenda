import { HttpClient, httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSlideToggleChange, MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { firstValueFrom, Observable } from 'rxjs';
import { AdminUser, SaveUser } from '../core/api-models';
import { roleLabel } from '../core/auth/auth-session';
import { errorMessage } from '../core/problem-details';
import { OwnPasswordDialog } from './own-password-dialog';
import { PasswordDialog } from './password-dialog';
import { UserDialog } from './user-dialog';

/**
 * Los usuarios del panel (D-26), solo para el dueño: crear, editar, cambiar la contraseña, activar y desactivar.
 * Nada se borra. Las reglas (correo único, nadie se desactiva ni se cambia el rol a sí mismo) las revisa la API; aquí
 * solo no se ofrece lo que va a rechazar.
 */
@Component({
  selector: 'app-users-page',
  imports: [
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatSlideToggleModule,
    MatTooltipModule,
  ],
  templateUrl: './users-page.html',
  styleUrl: './users-page.css',
})
export class UsersPage {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly users = httpResource<AdminUser[]>(() => '/api/panel/users');
  protected readonly activeCount = computed(() =>
    this.users.hasValue() ? this.users.value().filter((u) => u.isActive).length : 0,
  );
  protected readonly busyId = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly roleLabel = roleLabel;

  protected async create(): Promise<void> {
    const command = await this.ask(null);
    if (command)
      await this.run(null, () => this.http.post('/api/panel/users', command), 'Usuario creado.');
  }

  protected async edit(user: AdminUser): Promise<void> {
    const command = await this.ask(user);
    if (command) {
      await this.run(
        user.id,
        // Con la versión que se leyó: si alguien guardó antes, la API responde 409 (D-27).
        () => this.http.put(`/api/panel/users/${user.id}`, { ...command, version: user.version }),
        'Cambios guardados.',
      );
    }
  }

  protected async changePassword(user: AdminUser): Promise<void> {
    // La propia se cambia escribiendo la actual (D-28); la API no acepta este otro camino para uno mismo.
    if (user.isYou) {
      const changed = await firstValueFrom<boolean | undefined>(
        this.dialog.open(OwnPasswordDialog).afterClosed(),
      );
      if (changed) this.users.reload(); // Cambió la versión de su fila (D-27).
      return;
    }

    const password = await firstValueFrom<string | undefined>(
      this.dialog.open(PasswordDialog, { data: { name: user.name } }).afterClosed(),
    );
    if (password) {
      await this.run(
        user.id,
        () => this.http.put(`/api/panel/users/${user.id}/password`, { password }),
        `Contraseña de ${user.name} cambiada.`,
      );
    }
  }

  protected async setActive(user: AdminUser, change: MatSlideToggleChange): Promise<void> {
    const active = change.checked;
    const saved = await this.run(
      user.id,
      () =>
        this.http.post(`/api/panel/users/${user.id}/${active ? 'activate' : 'deactivate'}`, null),
      active
        ? `${user.name} puede volver a iniciar sesión.`
        : `${user.name} ya no puede iniciar sesión, y su sesión abierta se cerró.`,
    );
    // Si la API no lo aceptó, el dato no cambió y la lista recargada no movería el interruptor: se devuelve a mano.
    if (!saved) change.source.checked = !active;
  }

  private ask(user: AdminUser | null): Promise<SaveUser | undefined> {
    return firstValueFrom(this.dialog.open(UserDialog, { data: user }).afterClosed());
  }

  /** Envía el cambio y recarga la lista. Devuelve si se guardó. */
  private async run(
    id: string | null,
    request: () => Observable<unknown>,
    done: string,
  ): Promise<boolean> {
    this.busyId.set(id ?? 'new');
    this.error.set(null);
    try {
      await firstValueFrom(request());
      this.users.reload();
      this.snackBar.open(done, undefined, { duration: 4000 });
      return true;
    } catch (error) {
      this.error.set(errorMessage(error));
      return false;
    } finally {
      this.busyId.set(null);
    }
  }
}
