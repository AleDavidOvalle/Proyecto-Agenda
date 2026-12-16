import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import { AdminService, SaveService } from '../core/api-models';
import { ServicesPage } from './services-page';

const services = (): AdminService[] => [
  {
    id: 's1',
    name: 'Corte de cabello',
    durationMinutes: 30,
    price: 25000,
    isActive: true,
    version: 'v1',
  },
  { id: 's2', name: 'Tinte', durationMinutes: 90, price: 80000, isActive: false, version: 'v1' },
];

describe('ServicesPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<ServicesPage>;
  let dialogResult: SaveService | undefined;
  let notices: string[];

  const element = () => fixture.nativeElement as HTMLElement;
  const rows = () => [...element().querySelectorAll('.row:not(.head)')];

  // Después de guardar, la página vuelve a pedir la lista. No sirve whenStable: esperaría también esa petición.
  async function afterTheRequest() {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  beforeEach(async () => {
    notices = [];
    TestBed.configureTestingModule({
      imports: [ServicesPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MatDialog, useValue: { open: () => ({ afterClosed: () => of(dialogResult) }) } },
        { provide: MatSnackBar, useValue: { open: (message: string) => notices.push(message) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ServicesPage);
    fixture.detectChanges();
    TestBed.tick();
    http.expectOne('/api/panel/services').flush(services());
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  it('muestra todos los servicios, también los inactivos, con su duración y su estado', () => {
    expect(
      rows().map((r) => r.querySelector('.name')?.textContent?.replace('content_cut', '').trim()),
    ).toEqual(['Corte de cabello', 'Tinte']);
    expect(rows()[1].textContent).toContain('1 h 30 min');
    expect(rows()[1].classList).toContain('inactive');
    expect(element().querySelector('.footnote')?.textContent).toContain('1 de 2');
  });

  it('crea un servicio con lo que se llenó en el diálogo', async () => {
    dialogResult = { name: 'Cejas', durationMinutes: 15, price: 10000 };
    element().querySelector<HTMLButtonElement>('.header button')!.click();
    await afterTheRequest();

    const request = http.expectOne({ method: 'POST', url: '/api/panel/services' });
    expect(request.request.body).toEqual(dialogResult);
    request.flush(
      { id: 's3', ...dialogResult, isActive: true, version: 'v1' },
      { status: 201, statusText: 'Created' },
    );
    await afterTheRequest();
    http.expectOne('/api/panel/services').flush(services());
    expect(notices).toEqual(['Servicio creado.']);
  });

  it('si se cierra el diálogo sin guardar, no envía nada', async () => {
    dialogResult = undefined;
    element().querySelector<HTMLButtonElement>('.header button')!.click();
    await afterTheRequest();

    http.expectNone({ method: 'POST', url: '/api/panel/services' });
  });

  it('edita con PUT al servicio elegido', async () => {
    dialogResult = { name: 'Corte clásico', durationMinutes: 45, price: 30000 };
    rows()[0].querySelector<HTMLButtonElement>('button.edit')!.click();
    await afterTheRequest();

    const request = http.expectOne({ method: 'PUT', url: '/api/panel/services/s1' });
    // Con la versión que se leyó (D-27).
    expect(request.request.body).toEqual({ ...dialogResult, version: 'v1' });
    request.flush({});
    await afterTheRequest();
    http.expectOne('/api/panel/services').flush(services());
  });

  it('el interruptor activa o desactiva', async () => {
    rows()[0].querySelector<HTMLButtonElement>('mat-slide-toggle button')!.click();
    await afterTheRequest();

    http.expectOne({ method: 'POST', url: '/api/panel/services/s1/deactivate' }).flush({});
    await afterTheRequest();
    http.expectOne('/api/panel/services').flush(services());
    expect(notices[0]).toContain('ya no se ofrece');
  });

  it('si la API rechaza el cambio, muestra su mensaje', async () => {
    dialogResult = { name: 'Corte', durationMinutes: 30, price: 25000 };
    rows()[0].querySelector<HTMLButtonElement>('button.edit')!.click();
    await afterTheRequest();

    http
      .expectOne('/api/panel/services/s1')
      .flush(
        { title: 'El servicio necesita un nombre.' },
        { status: 400, statusText: 'Bad Request' },
      );
    await afterTheRequest();

    expect(element().querySelector('.banner')?.textContent).toContain(
      'El servicio necesita un nombre.',
    );
  });
});
