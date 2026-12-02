// CORE-56. The Member picker of plugin page commands (modal and inline create row): a search box
// fills the select that carries the member id. Options are built with new Option(text, value),
// never from markup. UI only: the server enforces the minimum length, the result cap, the
// permissions and the rate limit. Module, page and command come from the search box itself
// (modal) or from the form it belongs to (inline row).
(() => {
    if (window.clubGearPluginMemberPickerBound) {
        return;
    }

    window.clubGearPluginMemberPickerBound = true;

    const endpoint = '/api/plugin/page-member-search';
    const minTermLength = 3;
    const debounceMs = 250;
    const timers = new WeakMap();
    const requests = new WeakMap();

    const isSearchBox = target => target instanceof HTMLInputElement && target.hasAttribute('data-plugin-member-search');

    function setStatus(input, text) {
        const status = document.getElementById(input.getAttribute('aria-describedby') || '');
        if (status) {
            status.textContent = text;
        }
    }

    function fill(select, options) {
        select.replaceChildren(new Option(options.length > 0 ? 'Bitte wählen' : 'Bitte suchen', ''));
        options.forEach(option => select.add(new Option(String(option.displayName ?? ''), String(option.memberId))));
    }

    async function search(input) {
        const select = document.getElementById(input.getAttribute('aria-controls') || '');
        const context = input.hasAttribute('data-command-key') ? input : input.form;
        if (!select || !context) {
            return;
        }

        requests.get(input)?.abort();

        const query = input.value.trim();
        if (!query.split(/[\s,]+/).some(term => term.length >= minTermLength)) {
            setStatus(input, '');
            return;
        }

        const request = new AbortController();
        requests.set(input, request);

        try {
            const response = await fetch(endpoint, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]')?.value || ''
                },
                body: JSON.stringify({
                    moduleId: context.getAttribute('data-module-id'),
                    pageKey: context.getAttribute('data-page-key'),
                    commandKey: context.getAttribute('data-command-key'),
                    fieldKey: input.getAttribute('data-field-key'),
                    query
                }),
                signal: request.signal
            });

            if (response.status === 429) {
                setStatus(input, 'Zu viele Anfragen – bitte kurz warten');
                return;
            }

            if (!response.ok) {
                fill(select, []);
                setStatus(input, 'Suche fehlgeschlagen');
                return;
            }

            const result = await response.json();
            const options = Array.isArray(result) ? result : [];
            fill(select, options);
            setStatus(input, options.length > 0 ? `${options.length} Treffer` : 'Keine Treffer');
        } catch (error) {
            if (error?.name !== 'AbortError') {
                setStatus(input, 'Suche fehlgeschlagen');
            }
        }
    }

    document.addEventListener('input', event => {
        const input = event.target;
        if (!isSearchBox(input)) {
            return;
        }

        clearTimeout(timers.get(input));
        timers.set(input, setTimeout(() => search(input), debounceMs));
    });

    // Enter in the search box must not submit the command with a half-chosen member.
    document.addEventListener('keydown', event => {
        if (event.key === 'Enter' && isSearchBox(event.target)) {
            event.preventDefault();
        }
    });
})();
