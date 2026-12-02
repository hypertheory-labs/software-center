import { Component, inject, signal } from '@angular/core';
import { form, FormField, FormRoot, required } from '@angular/forms/signals';
import { injectDispatch } from '@ngrx/signals/events';
import { intentEvents } from '../../intents/intents-events';
import { vendorsStore } from '../../vendors/vendors-store';
import { ProposeItemAsk } from '../catalog-api';

const blank: ProposeItemAsk = { vendorId: '', name: '', release: '', description: '' };

@Component({
  selector: 'app-propose-item',
  imports: [FormField, FormRoot],
  template: `
    <h2 class="text-xl font-bold">Propose an item</h2>
    <p class="text-sm opacity-70">A manager has to approve it before it's in the catalog.</p>
    <form [formRoot]="form" class="flex flex-col gap-2">
      <label class="flex flex-col">
        Vendor
        <select class="select" [formField]="form.vendorId">
          <option value="">Choose one</option>
          @for (vendor of vendors.vendors(); track vendor.id) {
            <option [value]="vendor.id">{{ vendor.name }}</option>
          }
        </select>
        @if (form.vendorId().touched()) {
          @for (error of form.vendorId().errors(); track error.kind) {
            <span class="text-error text-sm">{{ error.message }}</span>
          }
        }
      </label>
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
      <button class="btn btn-primary" type="submit">Propose</button>
    </form>
  `,
})
export class ProposeItem {
  protected readonly vendors = inject(vendorsStore);
  readonly #intents = injectDispatch(intentEvents);
  readonly #model = signal(blank);

  // One id per thing they want. Submitting clears the form, and an empty form can't be submitted,
  // so a second click has nothing to send.
  protected readonly form = form(
    this.#model,
    (item) => {
      required(item.vendorId, { message: 'Whose is it?' });
      required(item.name, { message: 'An item needs a name.' });
      required(item.release, { message: 'Which release of it?' });
    },
    {
      submission: {
        action: async () => {
          this.#intents.asked({
            id: crypto.randomUUID(),
            kind: 'propose-item',
            ask: this.#model(),
          });
          this.form().reset(blank);
          return undefined;
        },
      },
    },
  );

  protected readonly fields = [
    { label: 'Name', of: this.form.name },
    { label: 'Release', of: this.form.release },
    { label: 'Description (optional)', of: this.form.description },
  ];
}
