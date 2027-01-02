import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PriceWatchDto } from '../models/price-watch.dto';
import { ConfirmationService } from '../shared/confirmation/confirmation.service';
import { PricesPage } from './prices-page';

describe('PricesPage', () => {
  const url = 'http://localhost:5076/api/prices/';
  const mixer: PriceWatchDto = {
    id: 1,
    url: 'https://www.shop.example/mixer',
    title: 'Mixer',
    price: 1299.5,
    currency: 'SEK',
    previousPrice: null,
    priceChangedAt: null,
    checkedAt: '2027-01-02T12:00:00Z',
    lastError: null,
  };

  function setup(watches: PriceWatchDto[] = [], emailNotifications = true) {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const fixture = TestBed.createComponent(PricesPage);
    const http = TestBed.inject(HttpTestingController);
    const el = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne(url).flush(watches);
    http
      .expectOne('http://localhost:5076/api/settings')
      .flush({ id: 1, userId: 1, darkMode: false, emailNotifications });
    fixture.detectChanges();

    const button = (text: string) =>
      Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.includes(text))!;
    const submit = (link: string) => {
      const input = el.querySelector<HTMLInputElement>('#price-link')!;
      input.value = link;
      input.dispatchEvent(new Event('input'));
      el.querySelector('form')!.dispatchEvent(new Event('submit'));
      fixture.detectChanges();
    };
    return { fixture, http, el, button, submit };
  }

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('shows the price, the shop and what has changed', () => {
    const { el } = setup([
      { ...mixer, previousPrice: 1500, priceChangedAt: '2027-01-02T12:00:00Z' },
      { ...mixer, id: 2, price: 1600, previousPrice: 1500, priceChangedAt: '2027-01-02T12:00:00Z' },
    ]);
    const [down, up] = Array.from(el.querySelectorAll('li'));

    expect(down.textContent).toContain('1,299.50 SEK');
    expect(down.textContent).toMatch(/Down from\s+1,500 SEK/);
    expect(down.textContent).toContain('shop.example');
    expect(down.querySelector('a')?.getAttribute('href')).toBe(mixer.url);
    expect(up.textContent).toMatch(/Up from\s+1,500 SEK/);
  });

  it('adds a product and lets the user check it', () => {
    const { fixture, http, el, submit } = setup();
    submit(' https://www.shop.example/mixer ');

    const request = http.expectOne(url);
    expect(request.request.body).toEqual({ url: mixer.url });
    submit('again');
    request.flush(mixer);
    fixture.detectChanges();

    expect(el.querySelector('[role="status"]')?.textContent).toContain('Mixer');
    expect(el.querySelectorAll('li').length).toBe(1);
    expect(el.querySelector<HTMLInputElement>('#price-link')?.value).toBe('');
  });

  it('asks for a link before sending anything', () => {
    const { el, submit } = setup();
    submit('  ');

    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Paste the link');
  });

  it.each([
    [400, { error: 'No price.' }, 'No price.'],
    [429, null, 'Wait a minute'],
    [500, null, 'Could not add the product'],
  ])('explains error %i and keeps the link', (status, body, text) => {
    const { fixture, http, el, submit } = setup();
    submit('https://shop.example/x');
    http.expectOne(url).flush(body, { status, statusText: 'Error' });
    fixture.detectChanges();

    expect(el.querySelector('[role="alert"]')?.textContent).toContain(text);
    expect(el.querySelector<HTMLInputElement>('#price-link')?.value).toBe('https://shop.example/x');
  });

  it('checks a price now and shows when that failed', () => {
    const { fixture, http, el, button } = setup([mixer]);
    button('Check now').click();
    button('Check').click();
    http.expectOne(`${url}1/check`).flush({ ...mixer, lastError: 'No price.' });
    fixture.detectChanges();

    expect(el.querySelector('li')?.textContent).toContain('The latest check failed. No price.');
    expect(button('Check now')).toBeTruthy();
  });

  it('removes a product only after confirmation', () => {
    const { fixture, http, el, button } = setup([mixer]);
    button('Remove').click();
    http.expectNone(`${url}1`);

    TestBed.inject(ConfirmationService).accept();
    http.expectOne({ method: 'DELETE', url: `${url}1` }).flush(null);
    fixture.detectChanges();

    expect(el.textContent).toContain('No products yet');
  });

  it.each([true, false])('says when emails are turned off (on: %s)', (emails) => {
    const { el } = setup([], emails);

    expect(el.textContent?.includes('Email notifications are turned off')).toBe(!emails);
  });

  it('drops a product that was removed somewhere else', () => {
    const { fixture, http, el, button } = setup([mixer]);
    button('Check now').click();
    http.expectOne(`${url}1/check`).flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();

    expect(el.querySelector('[role="alert"]')?.textContent).toContain('You no longer watch');
    expect(el.querySelectorAll('li').length).toBe(0);
  });

  it('loads the list when a product is added after a failed load', () => {
    const { fixture, http, el, submit } = setup();
    fixture.componentInstance['load']();
    http.expectOne(url).flush(null, { status: 500, statusText: 'Error' });
    submit(mixer.url);
    http.expectOne({ method: 'POST', url }).flush(mixer);
    http.expectOne({ method: 'GET', url }).flush([mixer]);
    fixture.detectChanges();

    expect(el.querySelectorAll('li').length).toBe(1);
  });

  it('can load again after an error', () => {
    const { fixture, http, el, button } = setup();
    fixture.componentInstance['load']();
    http.expectOne(url).flush(null, { status: 500, statusText: 'Error' });
    fixture.detectChanges();
    button('Try again').click();
    http.expectOne(url).flush([mixer]);
    fixture.detectChanges();

    expect(el.textContent).toContain('Mixer');
  });
});
