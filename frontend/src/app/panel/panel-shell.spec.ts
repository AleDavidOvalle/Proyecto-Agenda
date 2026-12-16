import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter, Router } from '@angular/router';
import { AuthSession } from '../core/auth/auth-session';
import { OwnPasswordDialog } from './own-password-dialog';
import { PanelShell } from './panel-shell';

describe('PanelShell', () => {
  it('muestra las secciones del panel y cierra la sesión', async () => {
    const session = {
      userName: () => 'Administrador',
      roleLabel: () => 'Dueño',
      isOwner: () => true,
      logout: vi.fn(),
    };
    TestBed.configureTestingModule({
      imports: [PanelShell],
      providers: [provideRouter([]), { provide: AuthSession, useValue: session }],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(PanelShell);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    const links = [...element.querySelectorAll('a[mat-tab-link]')].map((a) => [
      a.textContent?.trim(),
      a.getAttribute('href'),
    ]);
    expect(links).toEqual([
      ['calendar_month Agenda', '/panel'],
      ['content_cut Servicios', '/panel/servicios'],
      ['group Empleados', '/panel/empleados'],
      ['manage_accounts Usuarios', '/panel/usuarios'],
    ]);
    expect(element.textContent).toContain('Administrador');
    expect(element.textContent).toContain('Dueño');

    element.querySelector<HTMLButtonElement>('button[aria-label="Cerrar sesión"]')!.click();
    expect(session.logout).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith(['/panel/login']);
  });

  it('al personal solo le muestra la agenda (D-25)', async () => {
    TestBed.configureTestingModule({
      imports: [PanelShell],
      providers: [
        provideRouter([]),
        {
          provide: AuthSession,
          useValue: {
            userName: () => 'Recepción',
            roleLabel: () => 'Personal',
            isOwner: () => false,
            logout: vi.fn(),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(PanelShell);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    const links = [...element.querySelectorAll('a[mat-tab-link]')].map((a) =>
      a.getAttribute('href'),
    );
    expect(links).toEqual(['/panel']);
    expect(element.textContent).toContain('Recepción');
    expect(element.textContent).toContain('Personal');

    // Cambiar la contraseña propia no es configuración del negocio: también la ve el personal (D-28).
    const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue(undefined as never);
    element.querySelector<HTMLButtonElement>('button[aria-label="Cambiar mi contraseña"]')!.click();
    expect(open).toHaveBeenCalledWith(OwnPasswordDialog);
  });

  it('la pestaña Agenda sigue marcada en la vista de semana (D-22)', async () => {
    @Component({ template: '' })
    class Empty {}
    TestBed.configureTestingModule({
      imports: [PanelShell],
      providers: [
        provideRouter([
          { path: 'panel/semana', component: Empty },
          { path: 'panel/servicios', component: Empty },
        ]),
        {
          provide: AuthSession,
          useValue: {
            userName: () => 'Ana',
            roleLabel: () => '',
            isOwner: () => true,
            logout: vi.fn(),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(PanelShell);
    const active = () =>
      [...(fixture.nativeElement as HTMLElement).querySelectorAll('a[mat-tab-link]')]
        .filter((a) => a.classList.contains('mdc-tab--active'))
        .map((a) => a.getAttribute('href'));

    await TestBed.inject(Router).navigateByUrl('/panel/semana?fecha=2026-12-10');
    await fixture.whenStable();
    expect(active()).toEqual(['/panel']);

    await TestBed.inject(Router).navigateByUrl('/panel/servicios');
    await fixture.whenStable();
    expect(active()).toEqual(['/panel/servicios']);
  });
});
