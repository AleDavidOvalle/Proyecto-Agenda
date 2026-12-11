import { CurrencyPipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSlideToggleChange, MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { firstValueFrom } from 'rxjs';
import { AdminService, SaveService } from '../core/api-models';
import { errorMessage } from '../core/problem-details';
import { durationLabel } from './durations';
import { ServiceDialog } from './service-dialog';

/** Los servicios del negocio (D-21): crear, editar, activar y desactivar. Nada se borra. */
@Component({
  selector: 'app-services-page',
  imports: [
    CurrencyPipe,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatSlideToggleModule,
    MatTooltipModule,
  ],
  templateUrl: './services-page.html',
  styleUrl: './services-page.css',
})
export class ServicesPage {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly services = httpResource<AdminService[]>(() => '/api/panel/services');
  protected readonly activeCount = computed(() =>
    this.services.hasValue() ? this.services.value().filter((s) => s.isActive).length : 0,
  );
  protected readonly busyId = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly durationLabel = durationLabel;

  protected async create(): Promise<void> {
    const command = await this.ask(null);
    if (command)
      await this.run(
        null,
        () => this.http.post('/api/panel/services', command),
        'Servicio creado.',
      );
  }

  protected async edit(service: AdminService): Promise<void> {
    const command = await this.ask(service);
    if (command) {
      await this.run(
        service.id,
        // Con la versión que se leyó: si alguien guardó antes, la API responde 409 (D-27).
        () =>
          this.http.put(`/api/panel/services/${service.id}`, {
            ...command,
            version: service.version,
          }),
        'Cambios guardados.',
      );
    }
  }

  protected async setActive(service: AdminService, change: MatSlideToggleChange): Promise<void> {
    const active = change.checked;
    const saved = await this.run(
      service.id,
      () =>
        this.http.post(
          `/api/panel/services/${service.id}/${active ? 'activate' : 'deactivate'}`,
          null,
        ),
      active
        ? `"${service.name}" se vuelve a ofrecer.`
        : `"${service.name}" ya no se ofrece. Las citas reservadas siguen igual.`,
    );
    // Si la API no lo aceptó, el dato no cambió y la lista recargada no movería el interruptor: se devuelve a mano.
    if (!saved) change.source.checked = !active;
  }

  private ask(service: AdminService | null): Promise<SaveService | undefined> {
    return firstValueFrom(this.dialog.open(ServiceDialog, { data: service }).afterClosed());
  }

  /** Envía el cambio y recarga la lista. Devuelve si se guardó. */
  private async run(
    id: string | null,
    request: () => ReturnType<HttpClient['post']>,
    done: string,
  ): Promise<boolean> {
    this.busyId.set(id ?? 'new');
    this.error.set(null);
    try {
      await firstValueFrom(request());
      this.services.reload();
      this.snackBar.open(done, undefined, { duration: 4000 });
      return true;
    } catch (error) {
      this.error.set(errorMessage(error));
      return false;
    } finally {
      this.busyId.set(null);
    }
  }
}
