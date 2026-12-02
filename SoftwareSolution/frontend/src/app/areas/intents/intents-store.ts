import { computed, inject } from '@angular/core';
import { mapResponse } from '@ngrx/operators';
import { signalStore, withComputed } from '@ngrx/signals';
import {
  removeAllEntities,
  setEntity,
  updateEntity,
  upsertEntities,
  withEntities,
} from '@ngrx/signals/entities';
import { Events, injectDispatch, on, withEventHandlers, withReducer } from '@ngrx/signals/events';
import { map, mergeMap, switchMap, tap } from 'rxjs';
import { authEffectEvents } from '../auth/auth-events';
import { appErrorEvents } from '../errors/error-events';
import { liveEvents } from '../live/live-events';
import { Intent, MyIntent, settle } from './intent';
import { IntentsApi, isRefusal } from './intents-api';
import { intentEffectEvents, intentEvents } from './intents-events';

/** Everything this person has asked for, and what came of it. */
export const intentsStore = signalStore(
  withEntities<MyIntent>(),
  withReducer(
    on(intentEvents.asked, ({ payload }) =>
      setEntity<MyIntent>({
        ...payload,
        status: 'sending',
        reason: null,
        made: null,
        existing: null,
        requestedAt: new Date().toISOString(),
        decidedAt: null,
        late: false,
      }),
    ),
    on(intentEvents.sendAgain, ({ payload }) =>
      updateEntity({ id: payload.id, changes: { status: 'sending' as const } }),
    ),
    on(intentEffectEvents.received, ({ payload }, state) =>
      upsertEntities(settled(state.entityMap, payload)),
    ),
    on(liveEvents.intentDecided, liveEvents.intentChanged, ({ payload }, state) =>
      upsertEntities(settled(state.entityMap, [payload])),
    ),
    // Only while we're still waiting: the stream may have told us the answer already.
    on(intentEffectEvents.unsure, ({ payload: { id } }, state) =>
      state.entityMap[id]?.status === 'sending'
        ? updateEntity({ id, changes: { status: 'unsure' as const } })
        : {},
    ),
    on(intentEffectEvents.refused, ({ payload: { id, reason } }, state) =>
      state.entityMap[id]?.status === 'sending'
        ? updateEntity({ id, changes: { status: 'refused' as const, reason } })
        : {},
    ),
    on(authEffectEvents.logoutSucceeded, () => removeAllEntities()),
  ),
  withComputed((store) => ({
    hasPending: computed(() => store.entities().some((e) => e.status === 'pending')),
    newestFirst: computed(() =>
      [...store.entities()].sort((a, b) => Date.parse(b.requestedAt) - Date.parse(a.requestedAt)),
    ),
  })),
  withEventHandlers(
    (
      store,
      events = inject(Events),
      api = inject(IntentsApi),
      errors = injectDispatch(appErrorEvents),
    ) => ({
      load$: events.on(liveEvents.subscribed).pipe(
        switchMap(() =>
          api.mine().pipe(
            mapResponse({
              next: (mine) => intentEffectEvents.received(mine),
              error: (error) => intentEffectEvents.loadFailed({ error }),
            }),
          ),
        ),
      ),
      send$: events.on(intentEvents.asked, intentEvents.sendAgain).pipe(
        map(({ payload }) => store.entityMap()[payload.id]),
        // mergeMap: asking for a second thing doesn't cancel the first.
        mergeMap(({ id, kind, ask }) =>
          api.ask(id, kind, ask).pipe(
            mapResponse({
              next: (intent) => intentEffectEvents.received([intent]),
              error: (e) =>
                isRefusal(e)
                  ? intentEffectEvents.refused({ id, reason: whyRefused(e.status, e.error) })
                  : intentEffectEvents.unsure({ id }),
            }),
          ),
        ),
      ),
      loadFailed$: events.on(intentEffectEvents.loadFailed).pipe(
        tap(({ payload }) =>
          errors.setError({
            error: `Couldn't get what you've asked for.`,
            feature: 'intents',
            originalError: payload.error,
          }),
        ),
      ),
    }),
  ),
);

const settled = (mine: Record<string, MyIntent>, theirs: Intent[]) =>
  theirs.map((t) => settle(mine[t.id], t));

function whyRefused(
  status: number,
  problem: { detail?: string; errors?: Record<string, string[]> } | null,
) {
  if (status === 401) return `You're not signed in any more.`;
  if (status === 403) return `You're not allowed to ask for that.`;
  return (
    Object.values(problem?.errors ?? {})
      .flat()
      .join(' ') ||
    problem?.detail ||
    `The request wasn't understood.`
  );
}
