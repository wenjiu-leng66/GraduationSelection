'use strict';
const addButton = (name, title) => btn(name, title, '', 'primary', 'plus');

const actionsCell = (items) => `<div class="buttons">${items.filter(Boolean).join('')}</div>`;
pages.users = async () => {
  const manage = can('user.manage'),
    assign = can('user.assign');
  [state.users, state.roles] = await Promise.all([api('users'), api('roles')]);
  tablePage(
    '用户管理',
    '为学院成员维护账号和角色，停用或重置密码会使原会话失效。',
    manage ? addButton('addUser', '新增用户') : '',
    state.users,
    [
      ['账号', 'number'],
      ['姓名', 'name'],
      ['专业 / 单位', 'major'],
      ['已分配角色', 'roles'],
      ['状态', (u) => pill(u.enabled ? '正常' : '停用', u.enabled ? 'green' : 'muted')],
      [
        '操作',
        (u) =>
          actionsCell([
            assign && btn('assign', '分配角色', u.id),
            manage && btn('resetPassword', '重置密码', u.id),
            manage &&
              state.user.id !== u.id &&
              btn('toggleUser', u.enabled ? '停用' : '启用', u.id, u.enabled ? 'link red-text' : 'link'),
          ]),
      ],
    ],
    {
      placeholder: '搜索账号、姓名、专业或角色',
      filters: [['enabled', '全部状态', ['正常', '停用'], (u) => (u.enabled ? '正常' : '停用')]],
    },
  );
};
actions.addUser = () =>
  formDialog(
    '新增用户',
    `<div class="two">${field('number', '学号 / 工号', '', { max: 32, attrs: 'pattern="[a-zA-Z0-9_.\\-]+"' })}${field('name', '姓名', '', { max: 40 })}</div>` +
      field('major', '专业 / 单位', '', { max: 80, optional: true }) +
      field('password', '初始密码', '', {
        min: 8,
        type: 'password',
        attrs: 'autocomplete="new-password"',
        placeholder: '至少 8 个字符',
      }) +
      (can('user.assign') ? choice('分配角色', state.roles) : ''),
    '创建用户',
    (d, fd) => save('users', { ...d, roleIds: fd.getAll('ids').map(Number) }, '已创建账号'),
  );
actions.assign = (id) => {
  const u = byId(state.users, id);
  formDialog(
    '分配角色 · ' + u.name,
    choice('可同时选择多个角色', state.roles, listIds(u.roleIds)),
    '保存授权',
    (_, fd) => save(`users/${id}/roles`, { ids: fd.getAll('ids').map(Number) }, '用户角色已更新'),
  );
};
actions.resetPassword = (id) =>
  formDialog(
    '重置密码 · ' + byId(state.users, id).name,
    field('password', '新密码', '', { min: 8, type: 'password', attrs: 'autocomplete="new-password"' }) +
      field('again', '确认密码', '', { min: 8, type: 'password', attrs: 'autocomplete="new-password"' }),
    '确认重置',
    (d) => save(`users/${id}/reset`, d, '密码已重置'),
    { danger: true },
  );
actions.toggleUser = (id) => {
  const u = byId(state.users, id);
  confirmAction(
    u.enabled ? '停用账号' : '启用账号',
    u.name + '（' + u.number + '）' + (u.enabled ? ' 将无法继续使用本系统。' : ' 将恢复登录权限。'),
    () => save(`users/${id}/enabled`, { enabled: !u.enabled }, '账号状态已更新'),
    u.enabled,
  );
};
pages.roles = async () => {
  [state.roles, state.points] = await Promise.all([api('roles'), api('permissions')]);
  tablePage(
    '角色授权',
    '用户的有效权限取所有已分配角色的权限并集。',
    can('role.manage') ? addButton('editRole', '新增角色') : '',
    state.roles,
    [
      ['角色名称', 'name'],
      ['说明', 'note'],
      ['成员数', (r) => r.memberCount],
      ['权限点', (r) => listIds(r.permissionIds).length + ' 项'],
      [
        '操作',
        (r) =>
          actionsCell([
            can('role.grant') && btn('grant', '配置权限', r.id),
            can('role.manage') && btn('editRole', '编辑', r.id),
            can('role.manage') && !r.memberCount && btn('deleteRole', '删除', r.id, 'link red-text'),
          ]),
      ],
    ],
  );
};
actions.editRole = (id) => {
  const r = byId(state.roles, id);
  formDialog(
    r ? '编辑角色' : '新增角色',
    field('name', '角色名称', r?.name, { max: 40 }) +
      field('note', '说明', r?.note, { max: 150, optional: true }),
    '保存角色',
    (d) => save('roles/' + (id || 0), d, '角色已保存'),
  );
};
actions.grant = (id) => {
  const role = byId(state.roles, id);
  formDialog(
    '配置权限 · ' + role.name,
    choice('勾选权限后，该角色的全部成员立即生效', state.points, listIds(role.permissionIds)),
    '保存授权',
    (_, fd) => save(`roles/${id}/permissions`, { ids: fd.getAll('ids').map(Number) }, '权限已更新'),
    { wide: true },
  );
};
actions.deleteRole = (id) =>
  confirmAction('删除角色', '将一并删除此角色的授权关系。', () =>
    save(`roles/${id}/delete`, {}, '角色已删除'),
  );
pages.points = async () => {
  state.points = await api('permissions');
  tablePage(
    '权限点',
    '系统权限点代码与服务端操作绑定。自定义代码可用于后续功能授权。',
    addButton('editPoint', '新增权限点'),
    state.points,
    [
      ['权限代码', (p) => `<code>${esc(p.code)}</code>`],
      ['权限名称', 'name'],
      ['来源', (p) => pill(p.builtIn ? '系统内置' : '自定义', p.builtIn ? 'muted' : 'blue')],
      [
        '操作',
        (p) =>
          actionsCell([
            btn('editPoint', '编辑', p.id),
            !p.builtIn && btn('deletePoint', '删除', p.id, 'link red-text'),
          ]),
      ],
    ],
  );
};
actions.editPoint = (id) => {
  const p = byId(state.points, id);
  formDialog(
    p ? '编辑权限点' : '新增权限点',
    field('code', '权限代码', p?.code, {
      max: 64,
      attrs: p?.builtIn ? 'readonly' : 'pattern="[a-z][a-z0-9_.\\-]*"',
      placeholder: '如 report.preview',
    }) + field('name', '权限名称', p?.name, { max: 60 }),
    '保存权限点',
    (d) => save('permissions/' + (id || 0), d, '权限点已保存'),
  );
};
actions.deletePoint = (id) =>
  confirmAction('删除权限点', '已分配给角色的权限点需要先解除授权。', () =>
    save(`permissions/${id}/delete`, {}, '权限点已删除'),
  );
pages.logs = async () =>
  tablePage(
    '操作日志',
    '按最近操作时间排列，记录办理人、对象与变更内容。',
    '',
    await api('logs'),
    [
      ['时间', (r) => fmt(r.createdAt)],
      ['操作人', (r) => `${esc(r.name)}<small>${esc(r.number)}</small>`],
      ['操作', 'action'],
      ['对象', 'target'],
      ['详情', 'detail'],
    ],
    { placeholder: '搜索操作、账号、对象或详情' },
  );
pages.exits = async () =>
  tablePage(
    '退出记录',
    '查询本学年由指导教师办理的退出和管理员撤销的录取。',
    '',
    await api('exits?batchId=' + state.batchId),
    [
      ['学生', (r) => esc(r.studentName) + '<small>' + esc(r.studentNumber) + '</small>'],
      ['课题', 'title'],
      ['状态', status],
      ['办理人', (r) => esc(r.operatorName) + '<small>' + esc(r.operatorNumber) + '</small>'],
      ['办理时间', (r) => fmt(r.changedAt)],
      ['办理理由', 'reason'],
    ],
    { placeholder: '搜索学生、办理人或理由' },
  );
const batchState = (b) =>
  b.publishedAt ? pill('已公布', 'blue') : b.isOpen ? pill('已开启', 'green') : pill('已关闭');
pages.batches = async () => {
  const manage = can('batch.manage');
  tablePage(
    '批次管理',
    '每个学年一个批次。操作须同时符合批次开关和对应的时间窗口（北京时间）。',
    manage ? addButton('editBatch', '新增批次') : '',
    state.batches,
    [
      ['学年', (b) => b.schoolYear + ' – ' + (b.schoolYear + 1)],
      ['志愿数', (b) => b.maxChoices],
      ['报名时间', (b) => fmt(b.applyStart) + '<br>' + fmt(b.applyEnd)],
      ['审核时间', (b) => fmt(b.reviewStart) + '<br>' + fmt(b.reviewEnd)],
      ['批次', batchState],
      [
        '操作',
        (b) =>
          b.publishedAt
            ? fmt(b.publishedAt)
            : actionsCell([
                manage && btn('editBatch', '编辑', b.id),
                manage && btn('toggleBatch', b.isOpen ? '关闭' : '开启', b.id),
                can('result.publish') && btn('publish', '公布结果', b.id),
                manage && btn('deleteBatch', '删除', b.id, 'link red-text'),
              ]),
      ],
    ],
  );
};
actions.editBatch = (id) => {
  const b = byId(state.batches, id);
  function dateField(name, title) {
    return field(name, title, b?.[name]?.slice(0, 16) || '', { type: 'datetime-local' });
  }
  formDialog(
    b ? '编辑批次' : '新增批次',
    `<div class="two">${field('schoolYear', '起始学年', b?.schoolYear || Math.max(new Date().getFullYear(), ...state.batches.map((b) => b.schoolYear + 1)), { type: 'number', min: 2000, max: 2199 })}
      ${field('maxChoices', '同时可报志愿数', b?.maxChoices || 3, { type: 'number', max: 50 })}
      ${dateField('applyStart', '报名开始')}${dateField('applyEnd', '报名截止')}${dateField('reviewStart', '审核开始')}${dateField('reviewEnd', '审核截止')}</div>
      <p class="sub">时间使用北京时间。两个窗口可以重叠，审核开始及截止不得分别早于报名开始及截止。</p>
      ${tick('isOpen', '开启批次', b?.isOpen)}`,
    '保存批次',
    (d) =>
      save(
        'batches/' + (id || 0),
        { ...d, schoolYear: +d.schoolYear, maxChoices: +d.maxChoices, isOpen: !!d.isOpen },
        '批次已保存',
        async (result) => {
          state.batchId = result.id;
          await refresh();
        },
      ),
    { wide: true },
  );
};
actions.toggleBatch = (id) => {
  const b = byId(state.batches, id);
  confirmAction(
    b.isOpen ? '关闭批次' : '开启批次',
    b.isOpen ? '将暂停该学年的报名与审核。' : '开启后仍按配置的时间生效。',
    () => save(`batches/${id}/toggle`, { enabled: !b.isOpen }, '批次状态已更新'),
    b.isOpen,
  );
};
actions.deleteBatch = (id) =>
  confirmAction('删除批次', '仅无课题的批次可以删除。', () => save(`batches/${id}/delete`, {}, '已删除批次'));
actions.publish = (id) =>
  confirmAction(
    '公布结果',
    '审核期结束后才能公布。剩余待审核报名将改为未通过，批次将锁定，无法再修改时间。',
    () => save(`batches/${id}/publish`, {}, '结果已公布'),
  );
pages.reports = async () => {
  if (!batch()) {
    $('#content').innerHTML = empty('暂无批次');
    return;
  }
  const data = can('report.read')
    ? await api('reports?batchId=' + state.batchId)
    : { matches: can('result.revoke') ? await api('matches?batchId=' + state.batchId) : [], missing: [] };
  const buttons = can('report.export')
    ? `<a class="primary" href="/api/export?batchId=${state.batchId}" download>${icon('download')}导出 Excel</a>`
    : '';
  const total = data.matches.length + data.missing.length;
  const stats = [
    ['有效课题', data.topics, 'book'],
    ['累计报名', data.applications, 'form'],
    ['录取人数', data.matches.length, 'cap'],
    ['录取率', total ? ((data.matches.length * 100) / total).toFixed(1) + '%' : '—', 'chart'],
  ];
  $('#content').innerHTML =
    head('双选统计', '按所选学年统计。录取率为已录取人数占已录取与未匹配总人数的比例。', buttons) +
    (can('report.read')
      ? `<div class="metrics">${stats.map(([name, value, symbol]) => `<div><span class="subject blue">${icon(symbol, 20)}</span>${label(name, value)}</div>`).join('')}</div>`
      : '') +
    '<div class="panel"><div class="tabs"></div><div id="list"></div></div>';
  if (!can('report.read') && !can('result.revoke')) {
    $('.panel').remove();
    return;
  }
  function tab(missing) {
    $('.tabs').innerHTML =
      `<button type="button" class="${missing ? '' : 'active'}">已录取（${data.matches.length}）</button>` +
      (can('report.read')
        ? `<button type="button" class="${missing ? 'active' : ''}">未匹配（${data.missing.length}）</button>`
        : '');
    $$('.tabs button').forEach((b, i) => (b.onclick = () => tab(i === 1)));
    const columns = [
      ['学号', 'studentNumber'],
      ['姓名', 'studentName'],
      ['专业', 'studentMajor'],
    ];
    if (!missing) columns.push(['归属课题', 'title'], ['指导教师', 'teachers']);
    if (!missing && can('result.revoke'))
      columns.push(['操作', (r) => btn('revoke', '撤销录取', r.id, 'link red-text')]);
    listing($('#list'), missing ? 'missing' : 'matches', missing ? data.missing : data.matches, columns, {
      placeholder: '搜索姓名、学号或专业',
    });
  }
  tab(false);
};
