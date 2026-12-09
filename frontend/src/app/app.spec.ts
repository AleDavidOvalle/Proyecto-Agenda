import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';

describe('App', () => {
  it('muestra el nombre del negocio que da la API y el enlace al panel', async () => {
    TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    TestBed.tick();
    TestBed.inject(HttpTestingController)
      .expectOne('/api/business')
      .flush({ name: 'Barbería La Navaja' });
    await fixture.whenStable();

    const toolbar = (fixture.nativeElement as HTMLElement).querySelector(
      'mat-toolbar',
    )?.textContent;
    expect(toolbar).toContain('Barbería La Navaja');
    expect(toolbar).toContain('Panel del negocio');
  });
});
