import { httpResource } from '@angular/common/http';
import { computed, Injectable } from '@angular/core';

/** El nombre del negocio, que viene de la configuración de la API (un solo negocio, D-04). */
@Injectable({ providedIn: 'root' })
export class Business {
  private readonly profile = httpResource<{ name: string }>(() => '/api/business');

  readonly name = computed(() => (this.profile.hasValue() ? this.profile.value().name : ''));
}
