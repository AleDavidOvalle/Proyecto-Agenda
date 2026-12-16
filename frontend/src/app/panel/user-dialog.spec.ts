import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { AdminUser } from '../core/api-models';
import { UserDialog } from './user-dialog';

describe('UserDialog', () => {
  let close: ReturnType<typeof vi.fn>;

  async function open(data: AdminUser | null) {
    close = vi.fn();
    TestBed.configureTestingModule({
      imports: [UserDialog],
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: data },
        { provide: MatDialogRef, useValue: { close } },
      ],
    });
    const fixture = TestBed.createComponent(UserDialog);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function type(element: HTMLElement, name: string, value: string) {
    const input = element.querySelector<HTMLInputElement>(`input[formcontrolname="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  const submit = (element: HTMLElement) =>
    element.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();

  it('para crear pide una contraseña de al menos 8 caracteres', async () => {
    const element = await open(null);
    type(element, 'name', 'Sofía');
    type(element, 'email', 'sofia@barberia.com');
    type(element, 'password', 'corta');

    submit(element);
    expect(close).not.toHaveBeenCalled();

    type(element, 'password', 'inicial-123');
    submit(element);
    expect(close).toHaveBeenCalledWith({
      name: 'Sofía',
      email: 'sofia@barberia.com',
      role: 'Staff',
      password: 'inicial-123',
    });
  });

  it('al editarse a sí mismo no deja cambiar el rol, y no manda contraseña', async () => {
    const element = await open({
      id: 'u1',
      name: 'Administrador',
      email: 'admin@barberia.com',
      role: 'Owner',
      isActive: true,
      isYou: true,
      version: 'v1',
    });

    expect(element.querySelector('input[formcontrolname="password"]')).toBeNull();
    expect(element.querySelector('mat-select')?.getAttribute('aria-disabled')).toBe('true');
    expect(element.textContent).toContain('No puedes cambiar tu propio rol.');

    submit(element);
    expect(close).toHaveBeenCalledWith({
      name: 'Administrador',
      email: 'admin@barberia.com',
      role: 'Owner',
    });
  });
});
