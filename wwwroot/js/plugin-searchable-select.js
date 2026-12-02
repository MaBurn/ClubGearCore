// Contract 1.23.0. PluginFieldSchema.Searchable: a Select or Combo field of a generic plugin page
// (modal and inline create row) becomes a combobox whose list filters while the user types.
// Progressive enhancement: the server-rendered control keeps carrying the value — a Select keeps
// its <select> (only option values), a Combo keeps its text input (free text allowed). Option text
// is set with textContent, never as markup. UI only: the plugin validates every argument.
(() => {
    if (window.clubGearPluginSearchableBound) {
        return;
    }

    window.clubGearPluginSearchableBound = true;

    let counter = 0;

    function optionsOf(control) {
        if (control instanceof HTMLSelectElement) {
            return Array.from(control.options)
                .filter(option => option.value !== '')
                .map(option => ({ value: option.value, label: option.text }));
        }

        return control.list
            ? Array.from(control.list.options).map(option => ({ value: option.value, label: option.label || option.value }))
            : [];
    }

    function enhance(control) {
        control.setAttribute('data-plugin-searchable-ready', '');

        const isSelect = control instanceof HTMLSelectElement;
        const options = optionsOf(control);
        const listId = `cg-searchable-${++counter}`;
        const wrapper = document.createElement('div');
        wrapper.className = 'cg-searchable position-relative';
        control.parentNode.insertBefore(wrapper, control);

        let input = control;
        if (isSelect) {
            input = document.createElement('input');
            input.type = 'text';
            input.className = control.className.replace('form-select', 'form-control');
            input.id = `${control.id || listId}-search`;
            input.placeholder = 'Tippen zum Suchen';
            input.required = control.required;
            const describedBy = control.getAttribute('aria-describedby');
            if (describedBy) {
                input.setAttribute('aria-describedby', describedBy);
            }

            Array.from(control.labels || []).forEach(label => { label.htmlFor = input.id; });
            wrapper.append(input, control);
            // The select stays in the form for the value and validation, out of sight and focus.
            control.classList.add('visually-hidden');
            control.tabIndex = -1;
            control.setAttribute('aria-hidden', 'true');
        } else {
            control.removeAttribute('list');
            wrapper.append(control);
        }

        input.autocomplete = 'off';
        input.setAttribute('role', 'combobox');
        input.setAttribute('aria-autocomplete', 'list');
        input.setAttribute('aria-expanded', 'false');
        input.setAttribute('aria-controls', listId);

        const list = document.createElement('ul');
        list.id = listId;
        list.className = 'dropdown-menu cg-searchable__list';
        list.setAttribute('role', 'listbox');
        wrapper.append(list);

        let shown = [];
        let active = -1;
        let typed = false;

        const selectedLabel = () => (isSelect && control.value !== '' ? control.selectedOptions[0]?.text ?? '' : input.value);
        const isOpen = () => list.classList.contains('show');

        function render() {
            const term = typed ? input.value.trim().toLocaleLowerCase('de') : '';
            shown = options.filter(option => term === ''
                || option.label.toLocaleLowerCase('de').includes(term)
                || option.value.toLocaleLowerCase('de').includes(term));
            active = Math.min(active, shown.length - 1);

            list.replaceChildren(...shown.map((option, index) => {
                const item = document.createElement('li');
                item.id = `${listId}-${index}`;
                item.className = `dropdown-item${index === active ? ' active' : ''}`;
                item.setAttribute('role', 'option');
                item.setAttribute('aria-selected', String(index === active));
                item.textContent = option.label;
                // mousedown keeps the focus in the input, so blur does not close the list first.
                item.addEventListener('mousedown', event => {
                    event.preventDefault();
                    choose(option);
                });
                return item;
            }));

            if (shown.length === 0) {
                const empty = document.createElement('li');
                empty.className = 'dropdown-item-text text-muted small';
                empty.textContent = isSelect ? 'Keine Treffer' : 'Keine Treffer – der Text wird so übernommen';
                list.append(empty);
            }

            if (active >= 0) {
                input.setAttribute('aria-activedescendant', `${listId}-${active}`);
                document.getElementById(`${listId}-${active}`)?.scrollIntoView({ block: 'nearest' });
            } else {
                input.removeAttribute('aria-activedescendant');
            }
        }

        function open() {
            render();
            list.classList.add('show');
            input.setAttribute('aria-expanded', 'true');
        }

        function close() {
            active = -1;
            list.classList.remove('show');
            input.setAttribute('aria-expanded', 'false');
            input.removeAttribute('aria-activedescendant');
        }

        function choose(option) {
            if (isSelect) {
                control.value = option.value;
                input.value = option.label;
            } else {
                input.value = option.value;
            }

            typed = false;
            close();
            control.dispatchEvent(new Event('change', { bubbles: true }));
        }

        // A Select accepts only a listed option: an exact label wins, empty clears, anything else reverts.
        function settleSelect() {
            const text = input.value.trim().toLocaleLowerCase('de');
            if (text === '') {
                control.value = '';
            } else {
                const match = options.find(option => option.label.toLocaleLowerCase('de') === text);
                if (match) {
                    control.value = match.value;
                }
            }

            input.value = selectedLabel();
        }

        input.addEventListener('focus', () => {
            typed = false;
            open();
        });

        input.addEventListener('input', () => {
            typed = true;
            active = -1;
            open();
        });

        input.addEventListener('keydown', event => {
            if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
                event.preventDefault();
                if (!isOpen()) {
                    open();
                }

                active = event.key === 'ArrowDown'
                    ? Math.min(active + 1, shown.length - 1)
                    : Math.max(active - 1, 0);
                render();
            } else if (event.key === 'Enter' && isOpen()) {
                const pick = active >= 0 ? shown[active] : (typed && shown.length === 1 ? shown[0] : null);
                if (pick) {
                    event.preventDefault();
                    choose(pick);
                }
            } else if (event.key === 'Escape' && isOpen()) {
                // Close the list, not the surrounding modal.
                event.preventDefault();
                event.stopPropagation();
                close();
            } else if (event.key === 'Tab') {
                close();
            }
        });

        input.addEventListener('blur', () => {
            close();
            if (isSelect) {
                settleSelect();
            }

            typed = false;
        });

        if (isSelect) {
            input.value = selectedLabel();
            // Host validation marks the select; mirror it on the visible input.
            new MutationObserver(() => input.classList.toggle('is-invalid', control.classList.contains('is-invalid')))
                .observe(control, { attributes: true, attributeFilter: ['class'] });
            control.form?.addEventListener('reset', () => setTimeout(() => { input.value = selectedLabel(); }));
        }
    }

    const scan = () => document
        .querySelectorAll('[data-plugin-searchable]:not([data-plugin-searchable-ready])')
        .forEach(enhance);

    // Modal fields are rendered on open, so enhance whatever appears later as well.
    new MutationObserver(scan).observe(document.body, { childList: true, subtree: true });
    scan();
})();
