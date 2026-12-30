(() => {
    const size = bytes => `${(bytes / 1024 / 1024).toLocaleString(undefined, { maximumFractionDigits: 1 })} MB`;
    async function poll() {
        try {
            const response = await fetch('/api/admin/catalogue', { cache: 'no-store', redirect: 'error' });
            if (!response.ok) throw new Error('Status unavailable');
            const job = await response.json();
            document.getElementById('import-state').textContent = job.state;
            document.getElementById('import-message').textContent = job.message;
            document.getElementById('import-progress').textContent = job.downloadedBytes
                ? `${size(job.downloadedBytes)} downloaded${job.totalBytes ? ` of ${size(job.totalBytes)} (${Math.floor(100 * job.downloadedBytes / job.totalBytes)}%)` : ''}` : '';
            document.getElementById('import-count').textContent = job.productCount == null ? '' : `${job.productCount.toLocaleString()} products`;
            document.getElementById('import-success').textContent = job.lastSuccessfulImportAt ? `Last successful import: ${new Date(job.lastSuccessfulImportAt).toLocaleString()}` : '';
            const elapsed = job.startedAt ? Math.max(0, Math.floor(((job.completedAt ? new Date(job.completedAt) : new Date()) - new Date(job.startedAt)) / 1000)) : 0;
            document.getElementById('import-elapsed').textContent = job.startedAt
                ? `Elapsed time: ${Math.floor(elapsed / 60)}m ${elapsed % 60}s` : '';
            document.getElementById('import-activity').replaceChildren(...(job.progressMessages || []).map(message => {
                const item = document.createElement('li');
                item.textContent = message;
                return item;
            }));
            const button = document.getElementById('start-import');
            button.disabled = job.running;
            if (job.lastSuccessfulImportAt) button.textContent = 'Update catalogue';
        } catch {
            document.getElementById('import-message').textContent = 'Unable to refresh progress. Check your connection or sign in again.';
        }
        window.setTimeout(poll, 3000);
    }
    poll();
})();