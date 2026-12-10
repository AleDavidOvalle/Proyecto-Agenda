import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AppointmentInTheWay } from '../core/api-models';
import { offsetOf } from '../core/business-time';

/**
 * El aviso de error de las páginas de configuración. Si la API respondió 409 con citas (D-21), las lista, cada una con
 * un link a su día en la agenda para cancelarla.
 */
@Component({
  selector: 'app-problem-banner',
  imports: [DatePipe, MatIconModule, RouterLink],
  template: `
    <div class="banner" role="alert">
      <p class="title"><mat-icon>error</mat-icon> {{ message() }}</p>
      @if (appointments().length > 0) {
        <ul>
          @for (a of appointments(); track a.id) {
            <li>
              <a [routerLink]="['/panel']" [queryParams]="{ fecha: a.start.slice(0, 10) }">
                {{ a.start | date: "EEE d 'de' MMM" : offsetOf(a.start) }} ·
                {{ a.start | date: 'h:mm a' : offsetOf(a.start) }}
              </a>
              — {{ a.customerName }}, {{ a.serviceName }}
            </li>
          }
        </ul>
      }
    </div>
  `,
  styles: `
    .banner {
      margin-bottom: 16px;
      padding: 12px 16px;
      border-radius: 12px;
      color: var(--mat-sys-on-error-container);
      background: var(--mat-sys-error-container);
    }

    .title {
      display: flex;
      align-items: flex-start;
      gap: 8px;
      margin: 0;
    }

    mat-icon {
      flex: none;
    }

    ul {
      margin: 8px 0 0;
      padding-left: 40px;
    }

    li + li {
      margin-top: 4px;
    }

    a {
      font-weight: 500;
      color: inherit;
    }
  `,
})
export class ProblemBanner {
  readonly message = input.required<string>();
  readonly appointments = input<AppointmentInTheWay[]>([]);
  protected readonly offsetOf = offsetOf;
}
