import { type } from '@ngrx/signals';
import { eventGroup } from '@ngrx/signals/events';
import { Intent } from './intent';

export const intentEvents = eventGroup({
  source: 'Intents',
  events: {
    /** Whoever asks makes the id, once per thing they want, not once per click. */
    asked: type<{ id: string; kind: string; ask: unknown }>(),
    sendAgain: type<{ id: string }>(),
  },
});

export const intentEffectEvents = eventGroup({
  source: 'Intents Effect Events',
  events: {
    received: type<Intent[]>(),
    unsure: type<{ id: string }>(),
    refused: type<{ id: string; reason: string }>(),
    loadFailed: type<{ error: unknown }>(),
  },
});
