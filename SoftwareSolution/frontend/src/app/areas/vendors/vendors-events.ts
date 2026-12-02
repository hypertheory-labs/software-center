import { type } from '@ngrx/signals';
import { eventGroup } from '@ngrx/signals/events';
import { VendorList } from './vendors-api';

export const vendorEvents = eventGroup({
  source: 'Vendors',
  events: {
    opened: type<void>(),
  },
});

export const vendorEffectEvents = eventGroup({
  source: 'Vendors Effect Events',
  events: {
    loaded: type<VendorList>(),
    loadFailed: type<{ error: unknown }>(),
  },
});
