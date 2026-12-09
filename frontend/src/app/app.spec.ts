import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';

describe('App', () => {
  it('muestra el nombre de la aplicación y el enlace al panel', async () => {
    TestBed.configureTestingModule({ imports: [App], providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const toolbar = (fixture.nativeElement as HTMLElement).querySelector(
      'mat-toolbar',
    )?.textContent;
    expect(toolbar).toContain('Agenda');
    expect(toolbar).toContain('Panel del negocio');
  });
});
