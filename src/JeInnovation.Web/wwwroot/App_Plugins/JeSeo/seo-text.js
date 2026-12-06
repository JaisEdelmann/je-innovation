// A text field for the "Søgning og AI" tab with a live length guide under it: how many characters
// have been typed, and a colour that says whether that is a good length for Google - green inside
// the range, orange close to it, red far from it. An empty field is fine (the site fills it in), so
// it gets a neutral note instead of a warning.
//
// Plain JavaScript on the backoffice's own Lit and UI library, so the site keeps its no-build rule.
// The ranges come from the data type's configuration: goodMin, goodMax, near and multiline.
import { LitElement, html, css } from '@umbraco-cms/backoffice/external/lit';
import { UmbChangeEvent } from '@umbraco-cms/backoffice/event';

export default class JeSeoTextElement extends LitElement {
  static properties = {
    value: { type: String },
    readonly: { type: Boolean },
    _goodMin: { state: true },
    _goodMax: { state: true },
    _near: { state: true },
    _multiline: { state: true },
  };

  constructor() {
    super();
    this.value = '';
    this._goodMin = 50;
    this._goodMax = 60;
    this._near = 10;
    this._multiline = false;
  }

  // Umbraco hands the data type's configuration over as a collection read by alias.
  set config(config) {
    const read = (alias, fallback) => config?.getValueByAlias(alias) ?? fallback;
    this._goodMin = Number(read('goodMin', this._goodMin));
    this._goodMax = Number(read('goodMax', this._goodMax));
    this._near = Number(read('near', this._near));
    this._multiline = read('multiline', false) === true;
  }

  #onInput(event) {
    this.value = event.target.value;
    this.dispatchEvent(new UmbChangeEvent());
  }

  #status(length) {
    if (length === 0) return { level: 'empty', text: 'Tomt – udfyldes automatisk' };
    if (length < this._goodMin - this._near) return { level: 'far', text: 'For kort' };
    if (length < this._goodMin) return { level: 'near', text: 'Lidt for kort' };
    if (length <= this._goodMax) return { level: 'good', text: 'God længde' };
    if (length <= this._goodMax + this._near) return { level: 'near', text: 'Lidt for lang – Google skærer enden af' };
    return { level: 'far', text: 'For lang – Google skærer enden af' };
  }

  render() {
    const text = this.value ?? '';
    const { level, text: verdict } = this.#status(text.length);
    const field = this._multiline
      ? html`<uui-textarea .value=${text} ?readonly=${this.readonly} auto-height @input=${this.#onInput}></uui-textarea>`
      : html`<uui-input .value=${text} ?readonly=${this.readonly} @input=${this.#onInput}></uui-input>`;

    return html`
      ${field}
      <div class="count ${level}" aria-live="polite">
        <span class="dot"></span>
        <strong>${text.length} tegn</strong>
        <span>${verdict} (bedst ${this._goodMin}–${this._goodMax})</span>
      </div>
    `;
  }

  static styles = css`
    :host { display: block; }
    uui-input, uui-textarea { width: 100%; }
    .count { display: flex; align-items: center; gap: 6px; margin-top: 6px; font-size: 12px; color: var(--uui-color-text-alt); }
    .dot { width: 8px; height: 8px; border-radius: 50%; background: var(--uui-color-border-emphasis); }
    .good strong { color: var(--uui-color-positive-standalone); }
    .good .dot { background: var(--uui-color-positive); }
    .near strong { color: var(--uui-color-warning-standalone); }
    .near .dot { background: var(--uui-color-warning); }
    .far strong { color: var(--uui-color-danger-standalone); }
    .far .dot { background: var(--uui-color-danger); }
  `;
}

customElements.define('je-seo-text', JeSeoTextElement);
