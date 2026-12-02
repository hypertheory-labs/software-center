import { type } from '@ngrx/signals';
import { eventGroup } from '@ngrx/signals/events';
import { Intent } from '../intents/intent';

/** What the BFF says on its event stream. They can arrive in any order. */
export const liveEvents = eventGroup({
  source: 'Live Updates',
  events: {
    /** We're live from now on. Whatever we missed isn't coming, so look again. */
    subscribed: type<void>(),
    /** The whole intent, because a decided one never changes. */
    intentDecided: type<Intent>(),
    /** Only the version, because the list will change again. */
    vendorsChanged: type<{ version: number }>(),
    /** Nothing is arriving. We're trying to reconnect. */
    lost: type<void>(),
  },
});
