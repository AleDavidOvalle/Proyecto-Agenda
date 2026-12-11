import { Component, input } from '@angular/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { LiveStatus } from '../core/realtime/agenda-live';

/** Si la agenda se está actualizando sola (D-13): "En vivo", "Reconectando…" o sin actualizaciones. */
@Component({
  selector: 'app-live-badge',
  imports: [MatTooltipModule],
  template: `
    @switch (status()) {
      @case ('live') {
        <span class="live live-on" role="status"><span class="dot"></span> En vivo</span>
      }
      @case ('reconnecting') {
        <span class="live" role="status">Reconectando…</span>
      }
      @case ('offline') {
        <span
          class="live live-off"
          role="status"
          matTooltip="Recarga la página para volver a conectarte"
        >
          Sin actualizaciones en vivo
        </span>
      }
    }
  `,
  styleUrl: './live-badge.css',
})
export class LiveBadge {
  readonly status = input.required<LiveStatus>();
}
