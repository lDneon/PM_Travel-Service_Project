(() => {
    const form = document.querySelector('[data-flight-form]');
    if (!form) return;
    const trip = form.querySelector('#flight-trip');
    const returnField = form.querySelector('.return-field');
    const returnInput = form.querySelector('#flight-return');
    const departureDate = form.querySelector('#flight-date');
    const status = form.querySelector('[role=status]');
    const submit = form.querySelector('[type=submit]');
    let live = form.dataset.live === 'true';
    const sourceNote = form.querySelector('[data-source-note]');
    const sampleNote = form.dataset.sampleNote;
    function syncTrip() {
        const roundtrip = live && trip.value === 'Roundtrip';
        returnField.hidden = !roundtrip;
        returnInput.disabled = !roundtrip;
        returnInput.required = roundtrip;
        returnInput.min = departureDate.value || departureDate.min;
        if (roundtrip && (!returnInput.value || returnInput.value < departureDate.value)) returnInput.value = departureDate.value;
    }
    form.querySelectorAll('[data-search-mode]').forEach(button => button.addEventListener('click', () => {
        live = button.dataset.searchMode === 'live';
        form.action = live ? form.dataset.liveUrl : form.dataset.sampleUrl;
        form.dataset.live = String(live);
        form.querySelectorAll('[data-search-mode]').forEach(item => item.setAttribute('aria-pressed', String(item === button)));
        trip.querySelector('[value=Roundtrip]').disabled = !live;
        if (!live) trip.value = 'OneWay';
        sourceNote.textContent = live ? 'Live fares depend on provider availability. Confirm the final price and traveller coverage with the seller.' : sampleNote;
        status.textContent = '';
        syncTrip();
    }));
    trip.addEventListener('change', syncTrip);
    departureDate.addEventListener('change', syncTrip);
    syncTrip();
    form.addEventListener('invalid', event => {
        const details = event.target.closest('details');
        if (details) details.open = true;
        status.textContent = 'Please check the highlighted search details.';
    }, true);
    form.addEventListener('submit', () => {
        status.textContent = live ? 'Checking live fares… This may take a few moments.' : 'Finding matching flights…';
        submit.disabled = true;
        form.setAttribute('aria-busy', 'true');
    });
    window.addEventListener('pageshow', () => {
        submit.disabled = false;
        form.removeAttribute('aria-busy');
        status.textContent = '';
    });
    form.querySelector('.swap-button').addEventListener('click', () => {
        const from = form.querySelector('#flight-departure');
        const to = form.querySelector('#flight-destination');
        [from.value, to.value] = [to.value, from.value];
        // Swapped routes are allowed by the existing search contract.
        [from.dataset.country, to.dataset.country] = [to.dataset.country, from.dataset.country];
        from.dispatchEvent(new Event('input', { bubbles: true }));
        to.dispatchEvent(new Event('input', { bubbles: true }));
    });
    for (const input of form.querySelectorAll('[data-airport-url], [data-airline-url]')) {
        const airport = !!input.dataset.airportUrl;
        const list = document.getElementById(input.getAttribute('aria-controls'));
        let timer, request, generation = 0, active = -1, items = [];
        function close() {
            list.hidden = true;
            input.setAttribute('aria-expanded', 'false');
            input.removeAttribute('aria-activedescendant');
            active = -1;
        }
        function cancel() { clearTimeout(timer); request?.abort(); generation++; }
        function select(index) {
            if (!items[index]) return;
            input.value = airport ? items[index].iata : items[index].name;
            cancel(); close();
            input.setCustomValidity('');
            input.focus();
        }
        function render(message) {
            list.replaceChildren();
            active = -1;
            input.removeAttribute('aria-activedescendant');
            if (message) {
                const li = document.createElement('li');
                li.className = 'lookup-message'; li.textContent = message; li.setAttribute('role', 'presentation'); list.append(li);
            } else items.forEach((item, index) => {
                const li = document.createElement('li');
                li.id = `${list.id}-${index}`;
                li.setAttribute('role', 'option'); li.setAttribute('aria-selected', 'false');
                const heading = document.createElement('strong');
                heading.textContent = airport ? `${item.iata} · ${item.city}` : item.name;
                li.append(heading, airport ? item.name : (item.country || item.iata || ''));
                li.addEventListener('pointerdown', event => event.preventDefault());
                li.addEventListener('click', () => select(index));
                list.append(li);
            });
            list.hidden = false; input.setAttribute('aria-expanded', 'true');
        }
        input.addEventListener('input', () => {
            cancel(); close(); items = [];
            const q = input.value.trim();
            if (airport && /^[a-z]{3}$/i.test(q)) input.value = q.toUpperCase();
            if (q.length < 2) return;
            const version = generation;
            timer = setTimeout(async () => {
                request = new AbortController();
                const url = new URL(input.dataset.airportUrl || input.dataset.airlineUrl, location.href);
                url.searchParams.set('q', q);
                if (airport) url.searchParams.set('country', input.dataset.country || '');
                try {
                    const response = await fetch(url, { signal: request.signal });
                    if (!response.ok) throw new Error('Lookup unavailable');
                    const found = await response.json();
                    if (version !== generation || document.activeElement !== input) return;
                    if (!Array.isArray(found)) throw new Error('Invalid lookup response');
                    items = found;
                    render(items.length ? null : (airport ? 'No matches. Enter a three-letter airport code.' : 'No matches. You can enter an airline name.'));
                } catch (error) {
                    if (error.name !== 'AbortError' && version === generation && document.activeElement === input)
                        render(airport ? 'Lookup unavailable. Enter an airport code.' : 'Lookup unavailable. Enter an airline name.');
                }
            }, 180);
        });
        input.addEventListener('keydown', event => {
            if (event.key === 'Escape') { cancel(); close(); }
            if (list.hidden || !items.length) return;
            if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
                event.preventDefault();
                active = (active + (event.key === 'ArrowDown' ? 1 : -1) + items.length) % items.length;
                [...list.children].forEach((item, index) => item.setAttribute('aria-selected', String(index === active)));
                input.setAttribute('aria-activedescendant', list.children[active].id);
                list.children[active].scrollIntoView({ block: 'nearest' });
            } else if (event.key === 'Enter') {
                event.preventDefault(); select(active < 0 ? 0 : active);
            }
        });
        input.addEventListener('blur', () => { cancel(); close(); });
        document.addEventListener('pointerdown', event => {
            if (!input.parentElement.contains(event.target)) { cancel(); close(); }
        });
    }
})();
