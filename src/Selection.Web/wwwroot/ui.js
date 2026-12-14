'use strict';
// 公共控件、授权状态、请求和表单行为。用户提供的内容均通过 esc 写入页面。
const $ = (selector, root = document) => root.querySelector(selector);
const $$ = (selector, root = document) => [...root.querySelectorAll(selector)];
const esc = (value) =>
  String(value ?? '').replace(
    /[&<>"']/g,
    (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c],
  );
const app = $('#app'),
  modal = $('#modal'),
  notice = $('#notice');
const state = { rights: [], batches: [], batchId: 0, view: '', filters: {}, topics: [], mine: [] };
// 页面用会话返回的权限决定显示哪些操作。直接调用接口时，服务端 AccessFilter 仍会重新校验。
const can = (code) => state.rights.includes(code);
const batch = () => state.batches.find((b) => b.id === state.batchId);
const fmt = (d) => (d ? d.slice(0, 16).replace('T', ' ') : '—');
const shortTime = (d) => fmt(d).slice(5);
const listIds = (str) => (str ? str.split(',').map(Number) : []);
const byId = (rows, id) => rows.find((r) => r.id === Number(id));
const actions = {},
  pages = {};
const paths = {
  topics: 'M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z',
  form: 'M6 3h9l4 4v14H5V3h1M14 3v5h5M8 12h8m-8 4h6',
  cap: 'm2 9 10-5 10 5-10 5L2 9Zm4 3v5q6 5 12 0v-5m4-3v8',
  user: 'M16 8a4 4 0 1 1-8 0 4 4 0 0 1 8 0ZM4 21a8 7 0 0 1 16 0',
  team: 'M14 8a4 4 0 1 1-8 0 4 4 0 0 1 8 0ZM3 21a7 7 0 0 1 14 0M17 5q5 3 0 7m1 3q4 1 4 6',
  key: 'M14 13a6 6 0 1 0-3-3L3 18v3h4v-3h3l4-5Zm3-6h.1',
  time: 'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0ZM12 6v6l4 2',
  calendar: 'M3 6h18v15H3zM3 10h18M7 3v5m10-5v5',
  logout: 'M10 4H4v16h6m-1-8h12m-5-5 5 5-5 5',
  search: 'M17 10a7 7 0 1 1-14 0 7 7 0 0 1 14 0Zm-2 5 6 6',
  right: 'm9 5 7 7-7 7',
  left: 'm15 5-7 7 7 7',
  down: 'm5 9 7 7 7-7',
  arrow: 'M4 12h16m-7-7 7 7-7 7',
  close: 'M6 6l12 12m0-12L6 18',
  plus: 'M12 4v16M4 12h16',
  chart: 'M4 3v18h17M9 16v-5m5 5V6m5 10V9',
  shield: 'M12 2 4 6v6q0 6 8 10 8-4 8-10V6zM9 12l2 2 5-5',
  book: 'M12 6Q7 3 2 5v14q5-2 10 1 5-3 10-1V5q-5-2-10 1Zm0 0v14',
  mail: 'M2 5h20v14H2zM2 6l10 8L22 6',
  menu: 'M3 6h18M3 12h18M3 18h18',
  eye: 'M2 12q10-16 20 0-10 16-20 0Zm13 0a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z',
  lock: 'M5 10h14v11H5zM8 10V7a4 4 0 1 1 8 0v3m-4 4v3',
  code: 'm7 7-5 5 5 5m10-10 5 5-5 5M14 4l-4 16',
  download: 'M12 3v12m-5-5 5 5 5-5M4 15v6h16v-6',
  check: 'm4 12 5 5L20 6',
  refresh: 'M20 10a8 8 0 1 0-2 8m2-14v6h-6',
  filter: 'M3 6h18M6 12h12M9 18h6',
};
const icon = (name, size = 18) =>
  `<svg aria-hidden="true" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="${paths[name] || paths.book}"/></svg>`;
const btn = (action, label, id = '', cls = 'link', symbol = '', extra = '') =>
  `<button type="button" class="${cls}" data-do="${action}" data-id="${esc(id)}" ${extra}>${symbol ? icon(symbol) : ''}${label}</button>`;
const pill = (text, kind = 'muted') => `<span class="pill ${kind}">${esc(text)}</span>`;
const block = (title, content) =>
  `<section class="block"><h3>${esc(title)}</h3><div class="text">${content}</div></section>`;
const label = (a, b) => `<div class="pair"><small>${esc(a)}</small><strong>${esc(b ?? '—')}</strong></div>`;
const head = (title, description = '', buttons = '') =>
  `<div class="page-head"><div><h1>${esc(title)}</h1>${description ? `<p>${esc(description)}</p>` : ''}</div><div class="buttons">${buttons}</div></div>`;
const empty = (message = '没有符合条件的记录') =>
  `<div class="empty">${icon('book', 34)}<p>${esc(message)}</p></div>`;
let timer;
function toast(text) {
  notice.textContent = text;
  notice.hidden = false;
  clearTimeout(timer);
  timer = setTimeout(() => (notice.hidden = true), 3200);
}
async function api(path, body) {
  const options =
    body === undefined
      ? {}
      : {
          method: 'POST',
          headers: { 'Content-Type': 'application/json', 'X-Selection': 'web' },
          body: JSON.stringify(body),
        };
  const response = await fetch('/api/' + path, options);
  const data = await response.json().catch(() => null);
  if (!response.ok) {
    if (response.status === 401 && path !== 'login') loginPage();
    throw Error(
      data?.message || (response.status === 429 ? '请求过于频繁，请稍后再试' : '操作失败，请刷新后重试'),
    );
  }
  return data;
}
function showError(e) {
  const holder = modal.open ? $('.error', modal) : $('.error', app);
  if (holder) {
    holder.textContent = e.message;
    holder.scrollIntoView({ block: 'nearest' });
  } else toast(e.message);
}
function openDialog(title, body, wide = false) {
  modal.className = wide ? 'wide' : '';
  modal.innerHTML = `<div class="modal-head"><h2 id="modal-title">${esc(title)}</h2>${btn('cancel', '', '', 'icon', 'close', 'aria-label="关闭"')}</div><div class="modal-scroll">${body}</div>`;
  if (!modal.open) modal.showModal();
  $('.modal-scroll', modal).scrollTop = 0;
  $('input:not([type=checkbox]):not([type=file]),textarea', modal)?.focus();
}
const field = (key, title, value = '', options = {}) => {
  const {
    type = 'text',
    max = 100,
    min,
    optional = false,
    placeholder = '',
    attrs = '',
    hint = '',
  } = options;
  const rules = `name="${key}" ${optional ? '' : 'required'} placeholder="${esc(placeholder)}" ${attrs}`;
  const limits =
    type === 'number'
      ? `min="${min ?? 1}" max="${max}" step="1"`
      : `maxlength="${max}" ${min ? `minlength="${min}"` : ''}`;
  const control =
    type === 'textarea'
      ? `<textarea ${rules} ${limits} rows="4">${esc(value)}</textarea>`
      : `<input type="${type}" value="${esc(value)}" ${rules} ${limits}>`;
  return `<label class="field"><span>${esc(title)}${optional ? '' : '<b> *</b>'}</span>${control}${hint ? `<small>${esc(hint)}</small>` : ''}<em></em></label>`;
};
const tick = (name, title, checked = false, value = 'on') =>
  `<label class="tick"><input type="checkbox" name="${name}" value="${esc(value)}" ${checked ? 'checked' : ''}>${esc(title)}</label>`;
const choice = (title, items, selected = [], name = 'ids') =>
  block(
    title,
    `<div class="choices">${items.map((r) => tick(name, r.name, selected.includes(r.id), r.id)).join('') || '暂无选项'}</div>`,
  );
function bindForm(form, submit) {
  form.noValidate = true;
  function validate(input) {
    if (!input || !input.validity) return true;
    input.setCustomValidity('');
    if (input.required && !input.value.trim()) input.setCustomValidity('请填写此项');
    if (input.name === 'again' && input.value !== form.elements.password.value)
      input.setCustomValidity('两次密码不一致');
    if (input.files?.[0]?.size > 5242880) input.setCustomValidity('文件不能超过 5 MB');
    const tip = $('em', input.closest('label') || form);
    if (tip && input.closest('.field')) tip.textContent = input.validationMessage;
    input.setAttribute('aria-invalid', String(!input.validity.valid));
    return input.validity.valid;
  }
  form.addEventListener('input', (ev) => validate(ev.target));
  form.addEventListener('focusout', (ev) => {
    if (ev.target.matches('input,textarea')) validate(ev.target);
  });
  form.onsubmit = async (ev) => {
    ev.preventDefault();
    const bad = $$('input,textarea,select', form).filter((el) => !validate(el));
    if (bad.length) {
      bad[0].focus();
      return;
    }
    const button = $('[type=submit]', form);
    if (button.disabled) return;
    button.disabled = true;
    $('.error', form).textContent = '';
    try {
      const fd = new FormData(form);
      await submit(Object.fromEntries(fd), fd, form);
    } catch (e) {
      showError(e);
    } finally {
      button.disabled = false;
    }
  };
}
function formDialog(title, content, save, submit, options = {}) {
  openDialog(
    title,
    `<form>${content}<p role="alert" class="error"></p>
    <div class="form-actions">${btn('cancel', '取消', '', 'secondary')}<button type="submit" class="${options.danger ? 'danger' : 'primary'}">${esc(save)}</button></div></form>`,
    options.wide,
  );
  bindForm($('form', modal), submit);
}
function confirmAction(title, text, submit, danger = true) {
  formDialog(title, `<p class="confirm-copy">${esc(text)}</p>`, title, submit, { danger });
}
async function save(path, body, message, after = refresh) {
  const result = await api(path, body);
  modal.close();
  toast(message);
  await after(result);
}
actions.cancel = () => modal.close();
document.addEventListener('click', async (ev) => {
  const button = ev.target.closest('[data-do]');
  if (!button || button.disabled) return;
  const fn = actions[button.dataset.do];
  if (!fn) return;
  button.disabled = true;
  try {
    await fn(button.dataset.id, button);
  } catch (e) {
    showError(e);
  } finally {
    button.disabled = false;
  }
});

// 页面与对话框共用检索、空态、分页和键盘可达的操作。
function listing(container, key, rows, columns, options = {}) {
  const filters = options.filters || [];
  const f = (state.filters[key] ||= { q: '', page: 1 });
  const limit = options.limit || 8;
  const query = options.query || ((r) => Object.values(r).join(' '));
  const optionsHtml = (items, selected) =>
    items.map((v) => `<option ${v === selected ? 'selected' : ''}>${esc(v)}</option>`).join('');
  container.innerHTML = `<div class="toolbar"><label class="search">${icon('search')}
    <input type="search" aria-label="搜索" placeholder="${esc(options.placeholder || '搜索关键词')}" value="${esc(f.q)}"></label>
    ${filters.map(([name, title, values]) => `<select aria-label="${esc(title)}" data-filter="${name}"><option value="">${esc(title)}</option>${optionsHtml(values, f[name])}</select>`).join('')}
    ${btn('clear', '重置', '', 'quiet', 'refresh')}${options.tools || ''}</div>
    <div class="results"></div><div class="pagination"></div>`;
  const paint = () => {
    const visible = rows.filter(
      (r) =>
        query(r).toLowerCase().includes(f.q.trim().toLowerCase()) &&
        filters.every(([name, , , get]) => {
          const value = get ? get(r) : r[name];
          return !f[name] || (Array.isArray(value) ? value.includes(f[name]) : value === f[name]);
        }),
    );
    const n = Math.max(1, Math.ceil(visible.length / limit));
    f.page = Math.min(n, Math.max(1, f.page));
    const page = visible.slice((f.page - 1) * limit, f.page * limit);
    $('.results', container).innerHTML = !visible.length
      ? empty(rows.length ? '没有符合条件的记录，请调整搜索条件' : options.empty || '暂无记录')
      : options.card
        ? `<div class="cards">${page.map(options.card).join('')}</div>`
        : `<div class="table-box"><table><thead><tr>${columns.map(([title]) => `<th>${esc(title)}</th>`).join('')}</tr></thead>
        <tbody>${page.map((r) => `<tr>${columns.map(([, cell]) => `<td>${typeof cell === 'function' ? cell(r) : esc(r[cell] || '—')}</td>`).join('')}</tr>`).join('')}</tbody></table></div>`;
    $('.pagination', container).innerHTML = `<span>共 ${visible.length} 条</span><div>
      <button type="button" class="icon prev" aria-label="上一页" ${f.page <= 1 ? 'disabled' : ''}>${icon('left', 16)}</button>
      <b>${f.page}</b> / ${n}<button type="button" class="icon next" aria-label="下一页" ${f.page >= n ? 'disabled' : ''}>${icon('right', 16)}</button></div>`;
    $('.prev', container).onclick = () => {
      f.page--;
      paint();
    };
    $('.next', container).onclick = () => {
      f.page++;
      paint();
    };
  };
  $('input[type=search]', container).oninput = (e) => {
    f.q = e.target.value;
    f.page = 1;
    paint();
  };
  $$('[data-filter]', container).forEach((select) => {
    const name = select.dataset.filter;
    f[name] = select.value;
    select.onchange = () => {
      f[name] = select.value;
      f.page = 1;
      paint();
    };
  });
  $('[data-do=clear]', container).onclick = () => {
    delete state.filters[key];
    listing(container, key, rows, columns, options);
  };
  paint();
}
function tablePage(title, info, buttons, rows, columns, options = {}) {
  $('#content').innerHTML = head(title, info, buttons) + '<div class="panel" id="list"></div>';
  listing($('#list'), state.view, rows, columns, options);
}
