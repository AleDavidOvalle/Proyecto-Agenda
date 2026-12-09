import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    title: 'Reserva tu cita',
    loadComponent: () => import('./booking/booking-page').then((m) => m.BookingPage),
  },
  { path: '**', redirectTo: '' },
];
