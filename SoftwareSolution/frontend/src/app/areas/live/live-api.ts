import { Observable } from 'rxjs';
import { liveEvents } from './live-events';

type LiveEvent = ReturnType<(typeof liveEvents)[keyof typeof liveEvents]>;

export class LiveApi {
  /**
   * The event stream, for as long as someone is subscribed. A dropped connection is "lost", and
   * the browser reconnects by itself. An error means it has given up. Null is a heartbeat.
   */
  open() {
    return new Observable<LiveEvent | null>((subscriber) => {
      const source = new EventSource('/api/events');
      const hear = (name: string, toEvent: (data: string) => LiveEvent | null) =>
        source.addEventListener(name, (message) => subscriber.next(toEvent(message.data)));

      hear('subscribed', () => liveEvents.subscribed());
      hear('intent-decided', (data) => liveEvents.intentDecided(JSON.parse(data)));
      hear('intent-changed', (data) => liveEvents.intentChanged(JSON.parse(data)));
      hear('vendors-changed', (data) => liveEvents.vendorsChanged(JSON.parse(data)));
      hear('catalog-changed', (data) => liveEvents.catalogChanged(JSON.parse(data)));
      hear('role-changed', (data) => liveEvents.roleChanged(JSON.parse(data)));
      hear('heartbeat', () => null);

      source.onerror = () => {
        subscriber.next(liveEvents.lost());
        if (source.readyState === EventSource.CLOSED) {
          subscriber.error(new Error('The event stream was refused.'));
        }
      };
      return () => source.close();
    });
  }
}
