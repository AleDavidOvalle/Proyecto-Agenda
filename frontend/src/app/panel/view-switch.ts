import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';

/** Cambia entre la agenda del día y la de la semana (D-22), sin perder el día que se está mirando. */
@Component({
  selector: 'app-view-switch',
  imports: [RouterLink],
  template: `
    <nav class="switch" aria-label="Vista de la agenda">
      <a
        routerLink="/panel"
        [queryParams]="{ fecha: date() }"
        [attr.aria-current]="view() === 'day' ? 'page' : null"
        >Día</a
      >
      <a
        routerLink="/panel/semana"
        [queryParams]="{ fecha: date() }"
        [attr.aria-current]="view() === 'week' ? 'page' : null"
        >Semana</a
      >
    </nav>
  `,
  styles: `
    .switch {
      display: inline-flex;
      padding: 3px;
      border: 1px solid var(--app-border);
      border-radius: 999px;
      background: var(--mat-sys-surface-container-lowest);
    }

    a {
      padding: 6px 16px;
      border-radius: 999px;
      font: var(--mat-sys-label-large);
      color: var(--mat-sys-on-surface-variant);
      text-decoration: none;
      transition: background 120ms;
    }

    a:hover {
      background: var(--mat-sys-surface-container-high);
    }

    a[aria-current='page'] {
      color: var(--mat-sys-on-secondary-container);
      background: var(--mat-sys-secondary-container);
    }
  `,
})
export class ViewSwitch {
  readonly view = input.required<'day' | 'week'>();
  readonly date = input.required<string>();
}
