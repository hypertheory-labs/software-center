import { inject } from '@angular/core';
import { mapResponse } from '@ngrx/operators';
import { signalStore, withState } from '@ngrx/signals';
import { Events, injectDispatch, on, withEventHandlers, withReducer } from '@ngrx/signals/events';
import { filter, merge, switchMap, tap } from 'rxjs';
import { appErrorEvents } from '../errors/error-events';
import { liveEvents } from '../live/live-events';
import { Vendor, VendorsApi } from './vendors-api';
import { vendorEffectEvents, vendorEvents } from './vendors-events';

/** Our copy of the BFF's copy of the vendor list. It can be behind, and knows which version it is. */
export const vendorsStore = signalStore(
  withState<{ version: number | null; vendors: Vendor[] }>({ version: null, vendors: [] }),
  withReducer(on(vendorEffectEvents.loaded, ({ payload }) => payload)),
  withEventHandlers(
    (
      store,
      events = inject(Events),
      api = inject(VendorsApi),
      errors = injectDispatch(appErrorEvents),
    ) => ({
      load$: merge(
        events.on(vendorEvents.opened, liveEvents.subscribed),
        // We may have it already: these can arrive late, or after we looked for another reason.
        events
          .on(liveEvents.vendorsChanged)
          .pipe(filter(({ payload }) => payload.version > (store.version() ?? -1))),
      ).pipe(
        // switchMap: the newest look is the one that counts.
        switchMap(() =>
          api.list().pipe(
            mapResponse({
              next: (list) => vendorEffectEvents.loaded(list),
              error: (error) => vendorEffectEvents.loadFailed({ error }),
            }),
          ),
        ),
      ),
      loadFailed$: events
        .on(vendorEffectEvents.loadFailed)
        .pipe(
          tap(({ payload }) =>
            errors.setError({
              error: `Couldn't get the vendors.`,
              feature: 'vendors',
              originalError: payload.error,
            }),
          ),
        ),
    }),
  ),
);
