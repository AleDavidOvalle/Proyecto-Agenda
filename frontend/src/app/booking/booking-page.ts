import { BreakpointObserver } from '@angular/cdk/layout';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { afterNextRender, Component, computed, inject, Injector, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatStepper, MatStepperModule } from '@angular/material/stepper';
import { map } from 'rxjs';
import { Service } from '../core/api-models';
import { fromIsoDate, offsetOf, toIsoDate } from '../core/business-time';
import { initials } from '../panel/agenda-layout';
import { AnyEmployee, BookingStore, EmployeeChoice } from './booking-store';

const DateAndTimeStep = 2;

@Component({
  selector: 'app-booking-page',
  imports: [
    CurrencyPipe,
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatStepperModule,
  ],
  providers: [BookingStore], // Un estado nuevo cada vez que se abre la página.
  templateUrl: './booking-page.html',
  styleUrl: './booking-page.css',
})
export class BookingPage {
  protected readonly store = inject(BookingStore);
  private readonly injector = inject(Injector);
  private readonly stepper = viewChild.required(MatStepper);

  protected readonly anyEmployee = AnyEmployee;
  protected readonly today = new Date();
  protected readonly offsetOf = offsetOf;
  protected readonly initials = initials;

  /** En pantallas angostas el stepper va vertical y el resumen queda debajo. */
  protected readonly narrow = toSignal(
    inject(BreakpointObserver)
      .observe('(max-width: 840px)')
      .pipe(map((state) => state.matches)),
    { initialValue: false },
  );

  /** Las horas libres separadas en mañana, tarde y noche, para no mostrar una lista larga. */
  protected readonly timeGroups = computed(() => {
    const groups = [
      { label: 'Mañana', times: [] as string[] },
      { label: 'Tarde', times: [] as string[] },
      { label: 'Noche', times: [] as string[] },
    ];
    for (const start of this.store.times()) {
      const hour = Number(start.slice(11, 13)); // La hora del negocio, tal como viene.
      groups[hour < 12 ? 0 : hour < 18 ? 1 : 2].times.push(start);
    }
    return groups.filter((group) => group.times.length > 0);
  });

  protected readonly selectedDate = computed(() => {
    const date = this.store.date();
    return date ? fromIsoDate(date) : null;
  });

  // Esto solo ayuda al usuario a no enviar el formulario vacío; la API valida los datos de todos modos.
  protected readonly customerForm = inject(FormBuilder).nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(254)]],
    phone: ['', [Validators.required, Validators.maxLength(30)]],
  });

  protected chooseService(service: Service): void {
    this.store.selectService(service);
    this.advance();
  }

  protected chooseEmployee(employee: EmployeeChoice): void {
    this.store.selectEmployee(employee);
    this.advance();
  }

  protected chooseDate(date: Date | null): void {
    if (date) this.store.selectDate(toIsoDate(date));
  }

  protected chooseStart(start: string): void {
    this.store.selectStart(start);
    this.advance();
  }

  protected async book(): Promise<void> {
    if (this.customerForm.invalid) {
      this.customerForm.markAllAsTouched();
      return;
    }

    const booked = await this.store.book(this.customerForm.getRawValue());
    if (!booked && !this.store.start()) {
      // El turno se perdió (409): de vuelta a elegir otra hora, con las horas libres ya actualizadas.
      this.stepper().selectedIndex = DateAndTimeStep;
    }
  }

  protected startOver(): void {
    this.store.startOver();
    this.customerForm.reset();
  }

  /**
   * El stepper es lineal: no deja avanzar si el paso actual no está completo. El paso se marca completo cuando la
   * vista se actualiza con la nueva elección, así que se avanza después de ese render, no en el mismo instante.
   */
  private advance(): void {
    afterNextRender({ read: () => this.stepper().next() }, { injector: this.injector });
  }
}
