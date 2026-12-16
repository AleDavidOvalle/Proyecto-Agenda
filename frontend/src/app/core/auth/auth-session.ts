import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

/** Los roles del panel (D-25): el dueño configura el negocio; el personal usa la agenda. */
export type PanelRole = 'Owner' | 'Staff';

const RoleLabels: Record<PanelRole, string> = { Owner: 'Dueño', Staff: 'Personal' };

/** "Dueño" o "Personal". */
export function roleLabel(role: PanelRole): string {
  return RoleLabels[role];
}

/** Lo que devuelven POST /api/auth/login y PUT /api/panel/account/password. */
export interface LoginResult {
  accessToken: string;
  /** Cuándo vence el token (8 horas, D-10). */
  expiresAt: string;
  name: string;
  role: PanelRole;
}

const StorageKey = 'agenda.session';

/**
 * La sesión del panel. El token se guarda en sessionStorage (D-12): sobrevive a una recarga de la página, pero se
 * borra al cerrar la pestaña, algo útil en el computador de la recepción, que usa más de una persona.
 */
@Injectable({ providedIn: 'root' })
export class AuthSession {
  private readonly http = inject(HttpClient);
  private readonly session = signal<LoginResult | null>(readStoredSession());

  /** El nombre de quien inició sesión, para mostrarlo en el panel. */
  readonly userName = () => this.session()?.name ?? '';

  /** "Dueño" o "Personal", para mostrarlo junto al nombre. */
  readonly roleLabel = () => {
    const role = this.session()?.role;
    return role ? RoleLabels[role] : '';
  };

  /**
   * Si puede abrir la configuración del negocio. Solo sirve para no mostrar lo que no puede usar: quien decide es la
   * API, que responde 403 al personal (D-25).
   */
  readonly isOwner = () => this.session()?.role === 'Owner';

  async login(email: string, password: string): Promise<void> {
    const result = await firstValueFrom(
      this.http.post<LoginResult>('/api/auth/login', { email, password }),
    );
    this.store(result);
  }

  /**
   * Cambia la contraseña de quien tiene la sesión (D-28). La API cierra todas las sesiones abiertas con la anterior,
   * también esta, y devuelve un token nuevo para seguir.
   */
  async changePassword(currentPassword: string, newPassword: string): Promise<void> {
    const result = await firstValueFrom(
      this.http.put<LoginResult>('/api/panel/account/password', { currentPassword, newPassword }),
    );
    this.store(result);
  }

  logout(): void {
    sessionStorage.removeItem(StorageKey);
    this.session.set(null);
  }

  /**
   * El token, o null si no hay sesión o ya venció. Se revisa el vencimiento en cada llamada (no una sola vez), porque
   * el panel puede quedar abierto toda la jornada.
   */
  token(): string | null {
    const session = this.session();
    if (!session) return null;
    if (new Date(session.expiresAt).getTime() <= Date.now()) {
      this.logout();
      return null;
    }
    return session.accessToken;
  }

  isAuthenticated(): boolean {
    return this.token() !== null;
  }

  private store(result: LoginResult): void {
    sessionStorage.setItem(StorageKey, JSON.stringify(result));
    this.session.set(result);
  }
}

function readStoredSession(): LoginResult | null {
  try {
    const stored = sessionStorage.getItem(StorageKey);
    const session = stored ? (JSON.parse(stored) as Partial<LoginResult>) : null;
    // Una sesión guardada antes de D-25 no trae rol: se pide iniciar sesión otra vez, en vez de adivinarlo.
    return session?.accessToken && session.role ? (session as LoginResult) : null;
  } catch {
    return null; // Un valor dañado equivale a no tener sesión.
  }
}
