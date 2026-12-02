import { type } from '@ngrx/signals';
import { eventGroup } from '@ngrx/signals/events';
import { CatalogItem } from './catalog-api';

export const catalogEvents = eventGroup({
  source: 'Catalog',
  events: {
    opened: type<void>(),
  },
});

export const catalogEffectEvents = eventGroup({
  source: 'Catalog Effect Events',
  events: {
    loaded: type<{ approved: CatalogItem[]; proposed: CatalogItem[] }>(),
    loadFailed: type<{ error: unknown }>(),
  },
});
