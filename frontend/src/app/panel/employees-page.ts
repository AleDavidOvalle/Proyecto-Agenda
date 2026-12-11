import { HttpClient, httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSlideToggleChange, MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { firstValueFrom, Observable } from 'rxjs';
import { AdminEmployee, AdminService, AppointmentInTheWay, SaveEmployee } from '../core/api-models';
import { appointmentsInTheWay, errorMessage } from '../core/problem-details';
import { EmployeeDialog, EmployeeDialogData } from './employee-dialog';
import { ProblemBanner } from './problem-banner';

/** Los empleados del negocio (D-21): crear, renombrar, elegir sus servicios, activar y desactivar. Nada se borra. */
@Component({
  selector: 'app-employees-page',
  imports: [
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatSlideToggleModule,
    MatTooltipModule,
    ProblemBanner,
    RouterLink,
  ],
  templateUrl: './employees-page.html',
  styleUrl: './employees-page.css',
})
export class EmployeesPage {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly employees = httpResource<AdminEmployee[]>(() => '/api/panel/employees');
  protected readonly services = httpResource<AdminService[]>(() => '/api/panel/services');
  protected readonly serviceNames = computed(
    () =>
      new Map((this.services.hasValue() ? this.services.value() : []).map((s) => [s.id, s.name])),
  );
  protected readonly activeCount = computed(() =>
    this.employees.hasValue() ? this.employees.value().filter((e) => e.isActive).length : 0,
  );
  protected readonly busyId = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  /** Las citas que impiden el último cambio: hay que cancelarlas desde la agenda. */
  protected readonly inTheWay = signal<AppointmentInTheWay[]>([]);

  protected initials(name: string): string {
    return name
      .split(/\s+/)
      .slice(0, 2)
      .map((word) => word[0]?.toUpperCase() ?? '')
      .join('');
  }

  protected servicesOf(employee: AdminEmployee): string[] {
    const names = this.serviceNames();
    return employee.serviceIds.map((id) => names.get(id)).filter((name): name is string => !!name);
  }

  protected async create(): Promise<void> {
    const command = await this.ask(null);
    if (command)
      await this.run(null, this.http.post('/api/panel/employees', command), 'Empleado creado.');
  }

  protected async edit(employee: AdminEmployee): Promise<void> {
    const command = await this.ask(employee);
    if (command) {
      await this.run(
        employee.id,
        // Con la versión que se leyó: si alguien guardó antes, la API responde 409 (D-27).
        this.http.put(`/api/panel/employees/${employee.id}`, {
          ...command,
          version: employee.version,
        }),
        'Cambios guardados.',
      );
    }
  }

  protected async setActive(employee: AdminEmployee, change: MatSlideToggleChange): Promise<void> {
    const active = change.checked;
    const saved = await this.run(
      employee.id,
      this.http.post(
        `/api/panel/employees/${employee.id}/${active ? 'activate' : 'deactivate'}`,
        null,
      ),
      active
        ? `${employee.name} vuelve a recibir reservas.`
        : `${employee.name} ya no recibe reservas.`,
    );
    // Si la API no lo aceptó, el dato no cambió y la lista recargada no movería el interruptor: se devuelve a mano.
    if (!saved) change.source.checked = !active;
  }

  private ask(employee: AdminEmployee | null): Promise<SaveEmployee | undefined> {
    const data: EmployeeDialogData = {
      employee,
      services: this.services.hasValue() ? this.services.value() : [],
    };
    return firstValueFrom(this.dialog.open(EmployeeDialog, { data }).afterClosed());
  }

  /** Envía el cambio y recarga la lista. Devuelve si se guardó. */
  private async run(
    id: string | null,
    request: Observable<unknown>,
    done: string,
  ): Promise<boolean> {
    this.busyId.set(id ?? 'new');
    this.error.set(null);
    this.inTheWay.set([]);
    try {
      await firstValueFrom(request);
      this.employees.reload();
      this.snackBar.open(done, undefined, { duration: 4000 });
      return true;
    } catch (error) {
      this.error.set(errorMessage(error));
      this.inTheWay.set(appointmentsInTheWay(error));
      return false;
    } finally {
      this.busyId.set(null);
    }
  }
}
