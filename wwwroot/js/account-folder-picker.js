window.GalleryPages.mounts.push(({ document, fetch }) => {
  const form = document.querySelector('[data-account-folder-picker]');
  if (!form) return;

  const tree = form.querySelector('[data-account-folder-tree]');
  const status = form.querySelector('[data-account-folder-status]');
  const submit = form.querySelector('button[type="submit"]');
  const recipient = form.elements.namedItem('recipientId');
  const initialPath = form.dataset.initialFolder;
  const choices = new Map();
  const selected = new Set();
  let existing = new Map();
  let recipientRevision = 0;
  let pending = false;
  let errorMessage = '';

  function updateStatus() {
    submit.disabled = !recipient.value || pending || !!errorMessage || selected.size === 0;
    status.textContent = errorMessage || (pending ? 'Checking shared folders…'
      : selected.size > 0 ? `${selected.size} selected` : 'Select one or more folders.');
  }

  function showChoice(key, choice, badge) {
    const alreadyShared = existing.has(key);
    if (alreadyShared) selected.delete(key);
    choice.disabled = alreadyShared;
    choice.checked = alreadyShared || selected.has(key);
    badge.textContent = alreadyShared ? ` · Already shared (${existing.get(key) ? 'Edit' : 'Read-only'})` : '';
  }

  async function loadExisting() {
    const revision = ++recipientRevision;
    const account = recipient.value;
    pending = !!account;
    errorMessage = '';
    updateStatus();
    try {
      let grants = [];
      if (account) {
        const url = new URL(form.dataset.existingUrl, location.href);
        url.searchParams.set('recipientId', account);
        const response = await fetch(url, { cache: 'no-store' });
        if (!response.ok) throw new Error('The sharing status could not be loaded.');
        grants = await response.json();
      }
      if (revision !== recipientRevision) return;
      existing = new Map(grants.map(grant => [grant.key, grant.canEdit]));
      for (const [key, { choice, badge }] of choices) showChoice(key, choice, badge);
    } catch (error) {
      if (revision !== recipientRevision || error.name === 'AbortError') return;
      errorMessage = 'Could not check shared folders. Choose the account again to retry.';
    } finally {
      if (revision === recipientRevision) {
        pending = false;
        updateStatus();
      }
    }
  }
  recipient.addEventListener('change', loadExisting);

  async function list(path) {
    const url = new URL(form.dataset.foldersUrl, location.href);
    if (path) url.searchParams.set('path', path);
    const response = await fetch(url, { cache: 'no-store' });
    if (!response.ok) throw new Error('This folder could not be opened.');
    return response.json();
  }

  function addFolder(parent, path, name, key, preloaded) {
    const branch = document.createElement('div');
    const row = document.createElement('div');
    row.className = 'folder-tree-row';

    const toggle = document.createElement('button');
    toggle.type = 'button';
    toggle.className = 'button compact';
    toggle.textContent = '▸';
    toggle.setAttribute('aria-label', `Expand ${name}`);
    toggle.setAttribute('aria-expanded', 'false');

    const label = document.createElement('label');
    const choice = document.createElement('input');
    choice.type = 'checkbox';
    choice.name = 'folders';
    choice.value = path;
    const badge = document.createElement('small');
    choices.set(key, { choice, badge });
    showChoice(key, choice, badge);
    choice.addEventListener('change', () => {
      if (choice.checked) selected.add(key);
      else selected.delete(key);
      updateStatus();
    });
    label.append(choice, document.createTextNode(name), badge);
    row.append(toggle, label);

    const children = document.createElement('div');
    children.className = 'folder-tree-children';
    children.hidden = true;
    branch.append(row, children);
    parent.append(branch);
    let loaded = false;

    async function expand() {
      children.hidden = false;
      toggle.textContent = '▾';
      toggle.setAttribute('aria-label', `Collapse ${name}`);
      toggle.setAttribute('aria-expanded', 'true');
      if (loaded) return;
      toggle.disabled = true;
      try {
        const result = preloaded ?? await list(path);
        loaded = true;
        for (const child of result.children) addFolder(children, child.path, child.name, child.key);
      } catch (error) {
        if (error.name !== 'AbortError') status.textContent = error.message;
      } finally {
        toggle.disabled = false;
      }
    }

    toggle.addEventListener('click', () => {
      if (children.hidden) {
        void expand();
      } else {
        children.hidden = true;
        toggle.textContent = '▸';
        toggle.setAttribute('aria-label', `Expand ${name}`);
        toggle.setAttribute('aria-expanded', 'false');
      }
    });
    if (preloaded || initialPath === path || initialPath.startsWith(path + '/')) void expand();
  }

  list().then(root => {
    addFolder(tree, root.root, root.rootName, root.rootKey, root);
    if (recipient.value && recipientRevision === 0) void loadExisting();
    else updateStatus();
  }).catch(error => {
    if (error.name !== 'AbortError') status.textContent = error.message;
  });
});
