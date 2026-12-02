import { Component, computed, inject, signal } from '@angular/core';
import { email, form, FormField, FormRoot, required, validate } from '@angular/forms/signals';
import { injectDispatch } from '@ngrx/signals/events';
import { intentEvents } from '../../intents/intents-events';
import { AddVendorAsk } from '../vendors-api';
import { vendorsStore } from '../vendors-store';

const blank = { name: '', url: '', poc: { name: '', email: '', phone: '' } };

@Component({
  selector: 'app-add-vendor',
  imports: [FormField, FormRoot],
  template: `
    <h2 class="text-xl font-bold">Ask for a vendor</h2>
    <form [formRoot]="form" (focusin)="begin()" class="flex flex-col gap-2">
      @for (field of fields; track field.label) {
        <label class="flex flex-col">
          {{ field.label }}
          <input class="input" [formField]="field.of" />
          @if (field.of().touched()) {
            @for (error of field.of().errors(); track error.kind) {
              <span class="text-error text-sm">{{ error.message }}</span>
            }
          }
        </label>
      }
      @if (alreadyThere(); as vendor) {
        <p role="status" class="text-warning">
          {{ vendor.name }} is already at {{ vendor.domain }}. You can ask, but expect a no.
        </p>
      }
      <button class="btn btn-primary" type="submit">Ask</button>
    </form>
  `,
})
export class AddVendor {
  readonly #vendors = inject(vendorsStore);
  readonly #intents = injectDispatch(intentEvents);

  readonly #model = signal(blank);

  // What they're asking for gets its id when they start filling it in, not when they click, so
  // however many times it's sent it's one request. The version is from then too: it's the list
  // they had in mind.
  #draft: { id: string; listVersion: number | null } | null = null;

  protected readonly form = form(
    this.#model,
    (vendor) => {
      required(vendor.name, { message: 'A vendor needs a name.' });
      required(vendor.url, { message: 'A vendor needs a web address.' });
      validate(vendor.url, ({ value }) =>
        !value() || domainOf(value())
          ? null
          : { kind: 'url', message: 'It should look like https://example.com.' },
      );
      required(vendor.poc.name, { message: 'Who do we talk to there?' });
      required(vendor.poc.email, { message: 'We need a way to reach them.' });
      email(vendor.poc.email, { message: `That isn't an email address.` });
    },
    {
      submission: {
        action: async () => {
          const { id, listVersion } = this.begin();
          const ask: AddVendorAsk = { ...this.#model(), listVersion };
          this.#intents.asked({ id, kind: 'add-vendor', ask });
          // Done here: what comes of it is in "What you've asked for", and they can ask for another.
          this.#draft = null;
          this.form().reset(blank);
          return undefined;
        },
      },
    },
  );

  protected readonly fields = [
    { label: 'Name', of: this.form.name },
    { label: 'Web address', of: this.form.url },
    { label: 'Contact name', of: this.form.poc.name },
    { label: 'Contact email', of: this.form.poc.email },
    { label: 'Contact phone (optional)', of: this.form.poc.phone },
  ];

  // A hint, not a rule. Our list may be behind, so only VendorManagement decides; this one is
  // live, so it can appear while they're typing.
  protected readonly alreadyThere = computed(() => {
    const domain = domainOf(this.#model().url);
    return domain === null ? undefined : this.#vendors.vendors().find((v) => v.domain === domain);
  });

  protected begin() {
    return (this.#draft ??= { id: crypto.randomUUID(), listVersion: this.#vendors.version() });
  }
}

function domainOf(url: string) {
  const parsed = URL.parse(url);
  return parsed && ['http:', 'https:'].includes(parsed.protocol) ? parsed.hostname : null;
}
