(function () {
    function formatDate(iso) {
        return new Date(iso + 'T00:00:00Z').toLocaleDateString('en-AU', {
            day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC'
        });
    }

    // ---------- dropdown popups (airports + dates) ----------
    function setupDropdown(dropdown) {
        const btn = dropdown.querySelector('.dropbtn');
        const content = dropdown.querySelector('.dropdown-content');
        const label = btn.querySelector('.dropbtn-label');
        const input = content.querySelector('input');
        const list = content.querySelector('.airport-results');
        const isAirport = !!input.dataset.airportUrl;
        const defaultText = label.textContent.trim();
        let timer, controller, items = [];

        function updateLabel() {
            const value = input.value.trim();
            if (!value) {
                label.textContent = defaultText;
                btn.classList.remove('has-value');
                return;
            }
            label.textContent = input.type === 'date'
                ? formatDate(value)
                : (input.dataset.display || value);
            btn.classList.add('has-value');
        }

        function pick(a) {
            input.value = a.iata;
            input.dataset.display = `${a.city} (${a.iata})`;
            list.innerHTML = '';
            items = [];
            updateLabel();
            content.classList.remove('show');
        }

        function render() {
            list.innerHTML = '';
            items.forEach(a => {
                const li = document.createElement('li');
                li.setAttribute('role', 'option');
                const strong = document.createElement('strong');
                strong.textContent = a.iata;
                li.append(strong, ` ${a.city}, ${a.country} – ${a.name}`);
                li.addEventListener('click', () => pick(a));
                list.appendChild(li);
            });
        }

        async function searchAirports() {
            const q = input.value.trim();
            if (q.length < 2) { items = []; render(); return; }
            controller?.abort();
            controller = new AbortController();
            const params = new URLSearchParams({ q, country: input.dataset.country || '' });
            try {
                const res = await fetch(`${input.dataset.airportUrl}?${params}`, { signal: controller.signal });
                items = await res.json();
                render();
            } catch (e) {
                if (e.name !== 'AbortError') { items = []; render(); }
            }
        }

        btn.addEventListener('click', () => {
            document.querySelectorAll('.dropdown-content.show').forEach(other => {
                if (other !== content) other.classList.remove('show');
            });
            content.classList.toggle('show');
            if (content.classList.contains('show')) input.focus();
        });

        if (isAirport) {
            input.addEventListener('input', () => {
                delete input.dataset.display;
                clearTimeout(timer);
                timer = setTimeout(searchAirports, 150);
            });
        } else {
            input.addEventListener('input', updateLabel);
            input.addEventListener('change', () => {
                updateLabel();
                content.classList.remove('show');
            });
        }

        input.addEventListener('keydown', e => {
            if (e.key === 'Enter') {
                e.preventDefault();
                if (isAirport && items.length) pick(items[0]);
                else { updateLabel(); content.classList.remove('show'); }
            }
        });

        updateLabel();
    }

    document.querySelectorAll('.dropdown').forEach(setupDropdown);

    document.addEventListener('click', e => {
        if (!e.target.closest('.dropdown')) {
            document.querySelectorAll('.dropdown-content.show').forEach(c => c.classList.remove('show'));
        }
    });

    // ---------- roundtrip ----------
    const trip = document.getElementById('flight-trip');
    const returnDropdown = document.getElementById('return-dropdown');
    const returnInput = document.getElementById('flight-return');
    const departInput = document.getElementById('flight-date');

    if (trip && returnDropdown && returnInput && departInput) {
        function syncTripType() {
            const isRound = trip.value === 'Roundtrip';
            returnDropdown.hidden = !isRound;
            returnInput.required = isRound;
            returnInput.disabled = !isRound;
            if (!isRound) returnInput.value = '';
            else if (!returnInput.value) returnInput.value = departInput.value;
            returnInput.dispatchEvent(new Event('input'));
        }

        function syncReturnMin() {
            returnInput.min = departInput.value;
            if (returnInput.value && returnInput.value < departInput.value) {
                returnInput.value = departInput.value;
                returnInput.dispatchEvent(new Event('input'));
            }
        }

        trip.addEventListener('change', syncTripType);
        departInput.addEventListener('change', syncReturnMin);
        syncTripType();
        syncReturnMin();
    }

    // ---------- airline autocomplete ----------
    const airlineInput = document.getElementById('flight-airline');
    if (airlineInput && airlineInput.dataset.airlineUrl) {
        const airlineList = airlineInput.parentElement.querySelector('.airline-results');
        let airlineTimer, airlineController, airlineItems = [];

        function pickAirline(a) {
            airlineInput.value = a.name;
            airlineItems = [];
            airlineList.innerHTML = '';
        }

        function renderAirlines() {
            airlineList.innerHTML = '';
            airlineItems.forEach(a => {
                const li = document.createElement('li');
                li.setAttribute('role', 'option');
                const code = a.iata || a.icao;
                const strong = document.createElement('strong');
                strong.textContent = a.name;
                li.append(strong, code ? ` (${code})` : '', a.country ? ` – ${a.country}` : '');
                li.addEventListener('mousedown', e => { e.preventDefault(); pickAirline(a); });
                airlineList.appendChild(li);
            });
        }

        async function searchAirlines() {
            const q = airlineInput.value.trim();
            if (q.length < 2) { airlineItems = []; renderAirlines(); return; }
            airlineController?.abort();
            airlineController = new AbortController();
            try {
                const res = await fetch(`${airlineInput.dataset.airlineUrl}?q=${encodeURIComponent(q)}`,
                    { signal: airlineController.signal });
                airlineItems = await res.json();
                renderAirlines();
            } catch (e) {
                if (e.name !== 'AbortError') { airlineItems = []; renderAirlines(); }
            }
        }

        airlineInput.addEventListener('input', () => {
            clearTimeout(airlineTimer);
            airlineTimer = setTimeout(searchAirlines, 150);
        });

        airlineInput.addEventListener('keydown', e => {
            if (e.key === 'Enter' && airlineItems.length) {
                e.preventDefault();
                pickAirline(airlineItems[0]);
            } else if (e.key === 'Escape') {
                airlineItems = []; renderAirlines();
            }
        });

        airlineInput.addEventListener('blur', () => { airlineItems = []; renderAirlines(); });
    }
})();