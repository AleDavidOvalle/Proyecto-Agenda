import { Component, computed, inject, Signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatTabsModule } from '@angular/material/tabs';
import { MatTooltipModule } from '@angular/material/tooltip';
import {
  isActive,
  IsActiveMatchOptions,
  Router,
  RouterLink,
  RouterLinkActive,
  RouterOutlet,
} from '@angular/router';
import { AuthSession } from '../core/auth/auth-session';
import { OwnPasswordDialog } from './own-password-dialog';

/** El marco del panel: el menú (Agenda, Servicios…) y la sesión; cada sección se muestra debajo (D-21). */
@Component({
  selector: 'app-panel-shell',
  imports: [
    MatButtonModule,
    MatIconModule,
    MatTabsModule,
    MatTooltipModule,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
  ],
  template: `
    <div class="bar">
      <nav
        mat-tab-nav-bar
        mat-stretch-tabs="false"
        mat-align-tabs="start"
        [tabPanel]="panel"
        class="tabs"
        aria-label="Secciones del panel"
      >
        @for (link of visibleLinks(); track link.path) {
          <a
            mat-tab-link
            [routerLink]="link.path"
            routerLinkActive
            #active="routerLinkActive"
            [routerLinkActiveOptions]="link.exact ? exactly : withChildren"
            [active]="active.isActive || !!link.alsoActive?.()"
          >
            <mat-icon>{{ link.icon }}</mat-icon> {{ link.label }}
          </a>
        }
      </nav>
      <div class="account">
        <span class="user">
          {{ session.userName() }}
          @if (session.roleLabel(); as role) {
            <span class="role">· {{ role }}</span>
          }
        </span>
        <button
          mat-icon-button
          (click)="changePassword()"
          aria-label="Cambiar mi contraseña"
          matTooltip="Cambiar mi contraseña"
        >
          <mat-icon>key</mat-icon>
        </button>
        <button
          mat-icon-button
          (click)="logout()"
          aria-label="Cerrar sesión"
          matTooltip="Cerrar sesión"
        >
          <mat-icon>logout</mat-icon>
        </button>
      </div>
    </div>
    <mat-tab-nav-panel #panel>
      <router-outlet />
    </mat-tab-nav-panel>
  `,
  styles: `
    .bar {
      display: flex;
      align-items: center;
      gap: 16px;
      padding: 0 24px;
      border-bottom: 1px solid var(--app-border);
      background: var(--mat-sys-surface-container-lowest);
    }

    .tabs {
      flex: 1;
      min-width: 0;
      border-bottom: 0;
    }

    .tabs mat-icon {
      margin-right: 8px;
    }

    .account {
      display: flex;
      align-items: center;
      gap: 4px;
    }

    .user {
      color: var(--mat-sys-on-surface-variant);
    }

    .role {
      font: var(--mat-sys-label-medium);
    }

    @media (max-width: 600px) {
      .bar {
        padding: 0 8px;
      }

      .user,
      .tabs mat-icon {
        display: none;
      }

      .tabs a {
        min-width: 0;
        padding: 0 12px;
      }
    }
  `,
})
export class PanelShell {
  protected readonly session = inject(AuthSession);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);

  /** La pestaña se marca por la ruta, aunque traiga parámetros (por ejemplo, la agenda con ?fecha=). */
  protected readonly exactly: IsActiveMatchOptions = {
    paths: 'exact',
    queryParams: 'ignored',
    matrixParams: 'ignored',
    fragment: 'ignored',
  };
  /** Agenda sigue marcada en la vista de semana (D-22), que es otra ruta. */
  protected readonly weekActive = isActive('/panel/semana', this.router, this.exactly);
  /** Empleados sigue marcada en el horario de un empleado (/panel/empleados/…/horario). */
  protected readonly withChildren: IsActiveMatchOptions = { ...this.exactly, paths: 'subset' };

  protected readonly links: {
    path: string;
    label: string;
    icon: string;
    exact: boolean;
    alsoActive?: Signal<boolean>;
    /** Solo para el dueño (D-25). */
    ownerOnly?: boolean;
  }[] = [
    {
      path: '/panel',
      label: 'Agenda',
      icon: 'calendar_month',
      exact: true,
      alsoActive: this.weekActive,
    },
    {
      path: '/panel/servicios',
      label: 'Servicios',
      icon: 'content_cut',
      exact: false,
      ownerOnly: true,
    },
    { path: '/panel/empleados', label: 'Empleados', icon: 'group', exact: false, ownerOnly: true },
    {
      path: '/panel/usuarios',
      label: 'Usuarios',
      icon: 'manage_accounts',
      exact: false,
      ownerOnly: true,
    },
  ];

  /** El personal solo ve la agenda: las secciones de configuración no se muestran (D-25). */
  protected readonly visibleLinks = computed(() =>
    this.links.filter((link) => !link.ownerOnly || this.session.isOwner()),
  );

  /** Cada persona cambia la suya, con cualquier rol (D-28). */
  protected changePassword(): void {
    this.dialog.open(OwnPasswordDialog);
  }

  protected logout(): void {
    this.session.logout();
    void this.router.navigate(['/panel/login']);
  }
}
