import { recommendHolidays } from './holiday-recommendations.js';

export function holidayErrorMessage(error) {
    if (error.status === 503) return 'Holiday recommendations are currently unavailable. Please try again later.';
    if (error.status === 501) return 'Roundtrip recommendations are not available yet. Choose one-way.';
    if (error.status === 400) {
        const messages = Object.values(error.errors || {}).flat().filter(value => typeof value === 'string');
        return `Check your search details. ${messages.join(' ')}`.trim();
    }
    return 'We could not retrieve holiday recommendations. Please try again.';
}

export function initializeHome(document, window, recommend = recommendHolidays) {
    const flightForm = document.querySelector('#flight-form');
    const holidayForm = document.querySelector('#holiday-form');
    if (!flightForm || !holidayForm) return;
    // Reveal invalid traveler fields before the browser attempts to focus them.
    for (const form of [flightForm, holidayForm]) {
        form.addEventListener('invalid', event => {
            const details = event.target.closest('details');
            if (details) details.open = true;
        }, true);
        form.addEventListener('keydown', event => {
            if (event.key === 'Escape') {
                const details = event.target.closest('details');
                if (details?.open) {
                    details.open = false;
                    details.querySelector('summary').focus();
                }
            }
        });
    }
    flightForm.addEventListener('submit', () => {
        flightForm.querySelector('[role="status"]').textContent = 'Searching sample flights…';
    });
    window.addEventListener('pageshow', () => {
        flightForm.querySelector('[role="status"]').textContent = '';
    });

    const button = holidayForm.querySelector('button[type="submit"]');
    const status = holidayForm.querySelector('[role="status"]');
    const results = document.querySelector('#holiday-results');
    button.disabled = false;
    let controller;
    holidayForm.addEventListener('submit', async event => {
        event.preventDefault();
        controller?.abort();
        const current = new AbortController();
        controller = current;
        results.replaceChildren();
        status.textContent = 'Searching holiday destinations…';
        button.disabled = true;
        holidayForm.setAttribute('aria-busy', 'true');
        try {
            const criteria = Object.fromEntries(new FormData(holidayForm));
            const response = await recommend(criteria, { endpoint: holidayForm.action, signal: current.signal });
            if (current.signal.aborted) return;
            for (const recommendation of response.recommendations) {
                const card = document.createElement('article');
                card.className = 'recommendation';
                const heading = document.createElement('h3');
                heading.textContent = `${recommendation.destinationName} (${recommendation.destinationAirport})`;
                const fare = document.createElement('p');
                fare.textContent = `One-way base fare: ${recommendation.baseFareUsd} USD. Not a party total.`;
                const date = document.createElement('p');
                date.textContent = `Departure: ${recommendation.departureTime}`;
                card.append(heading, fare, date);
                results.append(card);
            }
            status.textContent = response.recommendations.length
                ? `Found ${response.recommendations.length} holiday options, ordered by base fare.`
                : 'No holiday destinations matched your search. Try different criteria.';
        } catch (error) {
            if (!current.signal.aborted) status.textContent = holidayErrorMessage(error);
        } finally {
            if (controller === current) {
                button.disabled = false;
                holidayForm.removeAttribute('aria-busy');
            }
        }
    });
    window.addEventListener('pagehide', () => controller?.abort());
}

if (typeof document !== 'undefined') initializeHome(document, window);
