(() => {
    const modal = document.getElementById('llm-testing-modal');
    modal.addEventListener('cancel', event => event.preventDefault());
    document.querySelectorAll('form[data-llm-test]').forEach(form => {
        form.addEventListener('submit', () => {
            if (form.dataset.llmTest === 'save' && !document.getElementById('Input_Enabled').checked) return;
            if (!modal.open) modal.showModal();
        });
    });
    window.addEventListener('pageshow', () => { if (modal.open) modal.close(); });
    const button = document.getElementById('load-models');
    const list = document.getElementById('Input_Model');
    const status = document.getElementById('models-message');

    button.addEventListener('click', async () => {
        button.disabled = true;

        status.textContent = 'Loading available models…';
        try {
            const form = button.closest('form');
            const response = await fetch('/api/admin/llm/models', {
                method: 'POST', redirect: 'error', cache: 'no-store',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': form.querySelector('[name="__RequestVerificationToken"]').value },
                body: JSON.stringify({ endpointUrl: document.getElementById('Input_EndpointUrl').value,
                    apiFormat: document.getElementById('Input_ApiFormat').value,
                    apiKey: document.getElementById('Input_ApiKey').value,
                    clearApiKey: document.getElementById('Input_ClearApiKey')?.checked || false })
            });
            if (!response.ok) throw new Error('Could not load models. Check the endpoint and your sign-in, then try again.');
            const result = await response.json();
            status.textContent = result.message.replace('Choose one below, or enter a model name manually.', 'Choose a model below.').replace('Enter the model name manually.', 'Check your provider supports model discovery.').replace('enter the model name manually if this provider does not support /models.', 'check that this provider supports /models.').replace('Install a model or enter its name manually.', 'Install a model, then load models again.').replace('Try again or enter the model name manually.', 'Try loading models again.');
            if (result.success && result.models?.length) {
                const selected = list.value;
                const ids = [...new Set([...(result.models || []), ...(selected ? [selected] : [])])];
                list.replaceChildren(new Option('Choose a model', ''), ...ids.map(id => new Option(id, id)));
                list.value = selected;
            }

        } catch (error) { status.textContent = error.message || 'Could not load models. Check the endpoint and try again.'; }
        finally { button.disabled = false; }
    });
})();