import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { Appointment } from '../core/api-models';
import { CancelPage } from './cancel-page';

const Booked: Appointment = {
  id: 'cita-1',
  serviceName: 'Corte',
  employeeId: 'laura',
  employeeName: 'Laura',
  start: '2026-12-10T09:00:00-05:00',
  end: '2026-12-10T09:30:00-05:00',
  status: 'Confirmed',
};

describe('CancelPage', () => {
  let http: HttpTestingController;

  async function open(query: Record<string, string>) {
    TestBed.configureTestingModule({
      imports: [CancelPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap(query) } },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CancelPage);
    fixture.detectChanges();
    TestBed.tick();
    return fixture;
  }

  const text = (fixture: { nativeElement: HTMLElement }) => fixture.nativeElement.textContent ?? '';

  afterEach(() => http.verify());

  it('muestra la cita y solo la cancela cuando el cliente confirma, con un POST', async () => {
    const fixture = await open({ cita: 'cita-1', codigo: 'abc' });
    const lookup = http.expectOne((r) => r.url === '/api/appointments/cita-1');
    expect(lookup.request.method).toBe('GET');
    expect(lookup.request.params.get('code')).toBe('abc');
    lookup.flush(Booked);
    await fixture.whenStable();

    expect(text(fixture)).toContain('¿Cancelar tu cita?');

    (fixture.nativeElement as HTMLElement)
      .querySelector<HTMLButtonElement>('button.danger')!
      .click();
    const cancel = http.expectOne('/api/appointments/cita-1/cancel');
    expect(cancel.request.method).toBe('POST');
    expect(cancel.request.body).toEqual({ code: 'abc' });
    cancel.flush({ ...Booked, status: 'Cancelled' });
    await fixture.whenStable();

    expect(text(fixture)).toContain('Tu cita quedó cancelada');
  });

  it('si ya no se puede cancelar, muestra el motivo que da la API', async () => {
    const fixture = await open({ cita: 'cita-1', codigo: 'abc' });
    http.expectOne((r) => r.url === '/api/appointments/cita-1').flush(Booked);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement)
      .querySelector<HTMLButtonElement>('button.danger')!
      .click();
    http
      .expectOne('/api/appointments/cita-1/cancel')
      .flush(
        { status: 400, title: 'Solo puedes cancelar hasta 2 horas antes de la cita.' },
        { status: 400, statusText: 'Bad Request' },
      );
    await fixture.whenStable();

    expect(text(fixture)).toContain('Solo puedes cancelar hasta 2 horas antes de la cita.');
  });

  it('con un link inválido avisa que no encontró la cita', async () => {
    const fixture = await open({ cita: 'cita-1', codigo: 'otro' });
    http
      .expectOne((r) => r.url === '/api/appointments/cita-1')
      .flush(
        { status: 404, title: 'El link para cancelar no es válido.' },
        { status: 404, statusText: 'Not Found' },
      );
    await fixture.whenStable();

    expect(text(fixture)).toContain('No encontramos tu cita');
    expect(text(fixture)).toContain('El link para cancelar no es válido.');
  });

  it('sin el id de la cita en el link no llama a la API', async () => {
    const fixture = await open({});
    await fixture.whenStable();

    expect(text(fixture)).toContain('No encontramos tu cita');
  });
});
