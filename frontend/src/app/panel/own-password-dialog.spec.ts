import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { provideRouter } from '@angular/router';
import { AuthSession } from '../core/auth/auth-session';
import { OwnPasswordDialog } from './own-password-dialog';

describe('OwnPasswordDialog', () => {
  let fixture: ComponentFixture<OwnPasswordDialog>;
  const changePassword = vi.fn();
  const close = vi.fn();
  const notice = vi.fn();

  const element = () => fixture.nativeElement as HTMLElement;

  function type(name: string, value: string) {
    const input = element().querySelector<HTMLInputElement>(`input[formcontrolname="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function submit() {
    element().querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await fixture.whenStable();
  }

  beforeEach(async () => {
    vi.resetAllMocks();
    TestBed.configureTestingModule({
      imports: [OwnPasswordDialog],
      providers: [
        provideRouter([]),
        { provide: AuthSession, useValue: { changePassword } },
        { provide: MatDialogRef, useValue: { close } },
        { provide: MatSnackBar, useValue: { open: notice } },
      ],
    });
    fixture = TestBed.createComponent(OwnPasswordDialog);
    await fixture.whenStable();
  });

  it('no envía nada sin la contraseña actual o con una nueva muy corta', async () => {
    type('next', 'nueva-clave-1');
    await submit();

    type('current', 'Secreta123!');
    type('next', 'corta12');
    await submit();

    expect(changePassword).not.toHaveBeenCalled();
  });

  it('cambia la contraseña, avisa y se cierra', async () => {
    changePassword.mockResolvedValue(undefined);
    type('current', 'Secreta123!');
    type('next', 'nueva-clave-1');
    await submit();

    expect(changePassword).toHaveBeenCalledWith('Secreta123!', 'nueva-clave-1');
    expect(notice.mock.calls[0][0]).toBe('Cambiaste tu contraseña.');
    expect(close).toHaveBeenCalledWith(true);
  });

  it('si la actual no es correcta, muestra el mensaje y sigue abierto', async () => {
    const title = 'La contraseña actual no es correcta.';
    changePassword.mockRejectedValue(new HttpErrorResponse({ status: 400, error: { title } }));
    type('current', 'no-es-esta');
    type('next', 'nueva-clave-1');
    await submit();

    expect(element().querySelector('[role="alert"]')?.textContent).toContain(title);
    expect(close).not.toHaveBeenCalled();
    expect(element().querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(
      false,
    );
  });
});
