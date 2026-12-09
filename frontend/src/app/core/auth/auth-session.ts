import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

/** Lo que devuelve POST /api/auth/login. */
export interface LoginResult {
  accessToken: string;
  /** Cuándo vence el token (8 horas, D-10). */
  expiresAt: string;
  name: string;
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

  async login(email: string, password: string): Promise<void> {
    const result = await firstValueFrom(
      this.http.post<LoginResult>('/api/auth/login', { email, password }),
    );
    sessionStorage.setItem(StorageKey, JSON.stringify(result));
    this.session.set(result);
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
}

function readStoredSession(): LoginResult | null {
  try {
    const stored = sessionStorage.getItem(StorageKey);
    return stored ? (JSON.parse(stored) as LoginResult) : null;
  } catch {
    return null; // Un valor dañado equivale a no tener sesión.
  }
}
