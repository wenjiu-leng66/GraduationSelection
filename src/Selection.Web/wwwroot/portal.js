'use strict';
const brand = `<div class="brand"><img src="mark.svg" alt="" width="39" height="39"><div><b>知选</b><span>毕设报名管理系统</span></div></div>`;
const navigation = [
  ['catalog', '课题广场', 'topics', ['catalog.read']],
  ['mine', '我的报名', 'form', ['apply.own']],
  ['result', '我的毕设', 'cap', ['apply.own']],
  ['guiding', '指导课题', 'book', ['topic.guide']],
  ['invitations', '联合指导邀请', 'mail', ['team.join']],
  ['students', '我指导的学生', 'team', ['topic.guide']],
  ['reports', '双选统计', 'chart', ['report.read', 'result.revoke', 'report.export']],
  ['batches', '批次管理', 'calendar', ['batch.manage', 'result.publish']],
  ['exits', '退出记录', 'logout', ['exit.read']],
  ['users', '用户管理', 'user', ['user.manage', 'user.assign']],
  ['roles', '角色授权', 'shield', ['role.manage', 'role.grant']],
  ['points', '权限点', 'key', ['permission.manage']],
  ['logs', '操作日志', 'time', ['audit.read']],
];
let loading = false;
function loginPage(message = '') {
  state.user = null;
  state.batchId = 0;
  state.view = '';
  state.filters = {};
  state.rights = [];
  if (modal.open) modal.close();
  history.replaceState({}, '', location.pathname);
  document.title = '登录 · 知选毕设报名管理系统';
  app.innerHTML = `<main class="login">
    <section class="cover">
      ${brand}
      <div class="cover-title"><h1>毕业设计<br>师生双选平台</h1><p>从选择研究方向，到确定指导教师。</p></div>
      <img class="campus" src="campus.svg" alt="">
    </section>
    <section class="login-side"><div class="login-inner">
      <div class="mobile-brand">${brand}</div>
      <h2>账号登录</h2><p>使用学号、工号或管理员账号登录</p>
      <form id="login">
        ${field('number', '账号', '', { max: 32, attrs: 'autocomplete="username"', placeholder: '请输入学号或工号' })}
        <div class="password-line">${field('password', '密码', '', { type: 'password', attrs: 'autocomplete="current-password"', placeholder: '请输入密码' })}
          ${btn('showPassword', '', '', 'icon', 'eye', 'aria-label="显示密码"')}</div>
        <p role="alert" class="error">${esc(message)}</p>
        <button type="submit" class="primary login-submit">登 录 ${icon('arrow')}</button>
      </form>
      <section id="demo" hidden><div class="demo-note"><span>演示账号</span><small>点击填入</small></div><div class="demo-row">
        ${[
          ['S001', '学生', 'cap'],
          ['T001', '教师', 'book'],
          ['admin', '管理员', 'shield'],
        ]
          .map(([number, name, glyph]) =>
            btn('demo', `<span>${name}<small>${number}</small></span>`, number, 'demo', glyph),
          )
          .join('')}</div></section>
    </div></section>
  </main>`;
  bindForm($('#login'), async (data) => {
    await api('login', data);
    await refresh();
  });
  fetch('/api/mode')
    .then((r) => (r.ok ? r.json() : {}))
    .then((data) => {
      if ($('#demo')) $('#demo').hidden = !data.demo;
    })
    .catch(() => {});
}
actions.showPassword = (_, button) => {
  const input = $('[name=password]', $('#login'));
  input.type = input.type === 'password' ? 'text' : 'password';
  button.setAttribute('aria-label', input.type === 'password' ? '显示密码' : '隐藏密码');
};
actions.demo = (id) => {
  const form = $('#login');
  form.elements.number.value = id;
  form.elements.password.value = 'Campus@2026';
  $$('input', form).forEach((input) => input.dispatchEvent(new Event('input', { bubbles: true })));
  $('.error', form).textContent = '';
  $('.login-submit', form).focus();
};
function viewFromUrl() {
  return location.hash.slice(1).split('/')[0];
}
function menu() {
  return navigation.filter(([, , , rights]) => rights.some(can));
}
function renderShell() {
  const user = state.user;
  const entries = menu();
  const fallback = can('report.read') ? 'reports' : entries[0]?.[0] || 'account';
  const requested = viewFromUrl();
  state.view = entries.some(([name]) => name === requested) ? requested : fallback;
  if (requested !== state.view) history.replaceState({}, '', '#' + state.view);
  const title = entries.find(([name]) => name === state.view)?.[1] || '账号信息';
  document.title = title + ' · 知选';
  const group = (name, items) =>
    items.length
      ? `<div class="group-title">${name}</div>${items
          .map(
            ([key, text, symbol]) =>
              `<a href="#${key}" ${state.view === key ? 'aria-current="page"' : ''}>${icon(symbol, 19)}${text}</a>`,
          )
          .join('')}`
      : '';
  const admin = entries.filter(([name]) => navigation.findIndex(([key]) => name === key) >= 6);
  app.innerHTML = `<div class="workspace">
    <aside>${brand}<nav>${group(
      '双选工作台',
      entries.filter((item) => !admin.includes(item)),
    )}${group('系统管理', admin)}</nav>
    <div class="profile"><div class="person"><span class="avatar">${esc(user.name.slice(0, 1))}</span><div><strong>${esc(user.name)}</strong><small>${esc(user.number)} · ${esc(user.roles || '未分配')}</small></div></div>
    <div class="user-links">${btn('password', '修改密码', '', 'quiet', 'lock')}${btn('logout', '退出登录', '', 'quiet', 'logout')}</div></div></aside>
    <button class="veil" type="button" data-do="menu" aria-label="关闭导航"></button>
    <div class="right-pane">
      <header><div class="crumbs">${btn('menu', '', '', 'icon mobile-menu', 'menu', 'aria-label="展开导航"')}<span>毕设双选</span>${icon('right', 14)}<strong>${title}</strong></div>
        <div class="header-tools"><label class="year">${icon('calendar', 17)}<select aria-label="切换学年" id="year">
          ${state.batches.map((b) => `<option value="${b.id}" ${b.id === state.batchId ? 'selected' : ''}>${b.schoolYear} – ${b.schoolYear + 1} 学年</option>`).join('') || '<option>暂无批次</option>'}
        </select></label>${btn('refresh', '', '', 'icon', 'refresh', 'aria-label="刷新数据" title="刷新数据"')}</div>
      </header>
      <main id="content"><div class="loading">正在加载…</div></main>
    </div></div>`;
  $('#year').onchange = async (e) => {
    state.batchId = Number(e.target.value);
    state.filters = {};
    if (location.hash.includes('/')) location.hash = state.view;
    else await refresh();
  };
  $$('nav a').forEach((a) => (a.onclick = () => $('.workspace').classList.remove('expanded')));
}
function go(view) {
  if (location.hash === '#' + view) return refresh();
  location.hash = view;
}
async function refresh() {
  if (loading) return;
  loading = true;
  const previous = location.hash;
  try {
    if (modal.open) modal.close();
    Object.assign(state, await api('session'));
    state.clock = Date.parse(state.now + '+08:00') - Date.now();
    if (!batch()) state.batchId = (state.batches.find((b) => b.isOpen) || state.batches[0])?.id || 0;
    renderShell();
    if (pages[state.view]) await pages[state.view]();
    else $('#content').innerHTML = empty('尚未分配业务权限，请联系管理员');
  } catch (e) {
    if (state.user && $('#content'))
      $('#content').innerHTML = empty(e.message) + btn('refresh', '刷新重试', '', 'secondary');
    else if (!$('#login')) loginPage(e.message);
  } finally {
    loading = false;
    if (previous && previous !== location.hash && state.user && viewFromUrl() !== state.view) refresh();
  }
}
actions.refresh = refresh;
actions.menu = () => $('.workspace').classList.toggle('expanded');
actions.logout = async () => {
  await api('logout', {});
  loginPage();
};
actions.password = () =>
  formDialog(
    '修改密码',
    field('oldPassword', '原密码', '', { type: 'password', attrs: 'autocomplete="current-password"' }) +
      field('password', '新密码', '', {
        type: 'password',
        min: 8,
        placeholder: '8 至 100 个字符',
        attrs: 'autocomplete="new-password"',
      }) +
      field('again', '再次输入新密码', '', {
        type: 'password',
        min: 8,
        attrs: 'autocomplete="new-password"',
      }),
    '保存密码',
    async (data) => {
      await api('password', data);
      loginPage();
      toast('密码已更新，请重新登录');
    },
  );
window.addEventListener('hashchange', () => {
  if (state.user) refresh();
});
refresh();
