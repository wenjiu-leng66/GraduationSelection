'use strict';
const appStates = {
  Pending: ['待审核', 'amber'],
  Accepted: ['已通过', 'green'],
  Rejected: ['未通过', 'red'],
  Withdrawn: ['已撤回', 'muted'],
  Invalid: ['失效', 'muted'],
  Exited: ['已退出', 'muted'],
  Revoked: ['已撤销', 'red'],
};
const status = (r) => pill(...appStates[r.state]);
const inWindow = (b, kind) => {
  const now = Date.now() + state.clock;
  return (
    b?.isOpen &&
    !b.publishedAt &&
    Date.parse(b[kind + 'Start'] + '+08:00') <= now &&
    now < Date.parse(b[kind + 'End'] + '+08:00')
  );
};
const appliedHere = () => state.mine.filter((a) => a.batchId === state.batchId);
const attachment = (r) =>
  r.fileName
    ? `<a href="/api/applications/${r.id}/file" class="link" download>${icon('download', 16)}${esc(r.fileName)}</a>`
    : '未上传附件';
function topicState(t) {
  if (t.state === 'Withdrawn') return ['已撤回', 'muted'];
  if (t.publishedAt) return ['已公布', 'blue'];
  if (t.accepted >= t.capacity) return ['已满额', 'amber'];
  if (t.state === 'Closed') return ['已关闭', 'muted'];
  if (!inWindow(t, 'apply')) return ['未开放', 'muted'];
  return ['可报名', 'green'];
}
function applyBlock(t) {
  const prior = state.mine.find((r) => r.topicId === t.id);
  if (prior) return '已报名 · ' + appStates[prior.state][0];
  if (state.mine.some((r) => r.state === 'Accepted')) return '已获录取，不能继续报名';
  if (appliedHere().filter((r) => r.state === 'Pending').length >= t.maxChoices) return '本批次志愿数已满';
  const current = topicState(t)[0];
  return current === '可报名' ? '' : '课题' + current;
}
function banner(b, teacher) {
  const used = appliedHere().filter((a) => a.state === 'Pending' || a.state === 'Accepted').length;
  const phase = teacher ? 'review' : 'apply';
  const open = inWindow(b, phase);
  const desc = teacher ? '审核' : '报名';
  const count = teacher ? state.topics.reduce((n, t) => n + t.pending, 0) : used;
  const right = teacher
    ? btn('newTopic', '发布课题', '', 'primary', 'plus')
    : btn('toMine', '我的报名', '', 'secondary', 'form');
  const personal = teacher || can('apply.own');
  return `<section class="batch-banner"><div class="batch-info"><h1>${teacher ? '指导课题' : '课题广场'}</h1>
    ${pill(b.publishedAt ? '结果已公布' : desc + (open ? '进行中' : '未开放'), open ? 'green' : 'muted')}
    <p>${icon('time', 16)}${desc}时间　${fmt(b[phase + 'Start'])} 至 ${fmt(b[phase + 'End'])}</p></div>
    ${
      personal
        ? `<div class="stub"><div><small>${teacher ? '待审核报名' : '已用志愿'}</small><strong>${count}<i>${teacher ? ' 份' : ` / ${b.maxChoices}`}</i></strong></div>
    ${!teacher || (can('topic.publish') && !b.publishedAt) ? right : ''}</div>`
        : ''
    }</section>`;
}
function topicCard(t, teacher) {
  const color = t.major.includes('数据') ? 'violet' : t.major.includes('计算机') ? 'cyan' : 'blue';
  const symbol = color === 'violet' ? 'chart' : color === 'cyan' ? 'book' : 'code';
  const isMine = state.mine.find((r) => r.topicId === t.id);
  const tag = teacher
    ? pill(t.isLead ? '主指导' : '联合指导', t.isLead ? 'blue' : 'violet')
    : isMine
      ? status(isMine)
      : pill(...topicState(t));
  const left = t.capacity - t.accepted;
  return `<article class="topic-card">
    <div class="card-top"><span class="subject ${color}">${icon(symbol, 19)}</span><small>${esc(t.major)}</small>${tag}</div>
    <h2>${esc(t.title)}</h2>
    <p class="advisor">${icon('user', 16)} ${esc(t.teachers)}${teacher ? '　' + pill(...topicState(t)) : ''}</p>
    <div class="card-foot"><div class="seats">${teacher ? `<span>待审 <b>${t.pending}</b></span>` : `<span>报名 <b>${t.applied}</b></span>`}
      <span>剩余 <b class="${left ? 'available' : ''}">${left}</b> / ${t.capacity}</span></div>
      ${btn(teacher ? 'roster' : 'detail', `${teacher ? '管理课题' : '查看详情'}${icon('right', 15)}`, t.id, 'link card-link')}</div>
    </article>`;
}
async function topicsPage(teacher) {
  const b = batch();
  if (!b) {
    $('#content').innerHTML = empty('暂时没有批次，请联系管理员');
    return;
  }
  [state.topics, state.mine] = await Promise.all([
    api(`topics?batchId=${b.id}&mine=${teacher}`),
    can('apply.own') ? api('mine') : [],
  ]);
  const id = teacher && Number(location.hash.split('/')[1]);
  if (id) return roster(id);
  $('#content').innerHTML = banner(b, teacher) + '<div id="list"></div>';
  const rows = state.topics;
  const majors = [...new Set(rows.map((r) => r.major))];
  const teachers = [...new Set(rows.flatMap((r) => r.teachers.split('、')))];
  listing($('#list'), state.view, rows, [], {
    card: (r) => topicCard(r, teacher),
    limit: 6,
    placeholder: '搜索课题、关键词或教师',
    empty: teacher ? '暂无指导课题，可以发布新课题或接受邀请' : '本批次还没有发布课题',
    query: (r) => [r.title, r.intro, r.requirements, r.teachers, r.major].join(' '),
    filters: [
      ['major', '全部专业', majors],
      ['teacher', '全部教师', teachers, (r) => r.teachers.split('、')],
      ['state', '全部状态', [...new Set(rows.map((r) => topicState(r)[0]))], (r) => topicState(r)[0]],
    ],
  });
}
pages.catalog = () => topicsPage(false);
pages.guiding = () => topicsPage(true);
actions.roster = (id) => go('guiding/' + id);
actions.toMine = () => go('mine');
const topicDetails = (t) => `<div class="modal-topic">${pill(...topicState(t))}<h2>${esc(t.title)}</h2>
  <div class="facts">${label('指导教师', t.teachers)}${label('面向专业', t.major)}${label('累计报名', t.applied + ' 人')}${label('剩余名额', t.capacity - t.accepted + ' / ' + t.capacity)}</div></div>
  ${block('课题简介', esc(t.intro))}${block('对学生的要求', esc(t.requirements))}
  ${block('报名时间', fmt(t.applyStart) + ' 至 ' + fmt(t.applyEnd))}${block('审核时间', fmt(t.reviewStart) + ' 至 ' + fmt(t.reviewEnd))}`;
actions.detail = (id) => {
  const t = byId(state.topics, id),
    reason = applyBlock(t);
  openDialog(
    '课题详情',
    topicDetails(t) +
      (can('apply.own')
        ? `<div class="form-actions">${reason ? pill(reason) : btn('apply', '填写报名', id, 'primary', 'form')}</div>`
        : ''),
  );
};
const pdfField = (
  r,
) => `<label class="field"><span>附件（选填）</span><input type="file" name="pdf" accept=".pdf,application/pdf"><small>仅支持 PDF，最大 5 MB。${r?.fileName ? '上传新文件会替换原附件。' : ''}</small><em></em></label>
  ${r?.fileName ? tick('removeFile', '移除现有附件 ' + r.fileName) : ''}`;
function applicationForm(t, r) {
  formDialog(
    r ? '修改报名' : '填写报名',
    `<h3>${esc(t.title)}</h3><p class="sub">指导教师　${esc(t.teachers)}</p>` +
      field('statement', '个人陈述', r?.statement, {
        type: 'textarea',
        max: 2000,
        placeholder: '介绍你的相关经历、技能和选题意向',
      }) +
      pdfField(r),
    r ? '保存修改' : '提交报名',
    async (data) => {
      const payload = { statement: data.statement, removeFile: !!data.removeFile };
      if (data.pdf?.size) {
        payload.fileName = data.pdf.name;
        payload.fileData = await new Promise((resolve, reject) => {
          const reader = new FileReader();
          reader.onload = () => resolve(reader.result.split(',')[1]);
          reader.onerror = () => reject(Error('读取文件失败，请重新选择'));
          reader.readAsDataURL(data.pdf);
        });
      }
      await save(
        r ? `applications/${r.id}/edit` : `topics/${t.id}/apply`,
        payload,
        r ? '报名已修改' : '报名已提交',
      );
    },
  );
}
actions.apply = (id) => applicationForm(byId(state.topics, id));
actions.editApplication = (id) => {
  const r = byId(state.mine, id);
  applicationForm(r, r);
};
actions.withdraw = (id) =>
  confirmAction('撤回报名', '撤回后会释放志愿名额，同一课题不能再次报名。', () =>
    save(`applications/${id}/withdraw`, {}, '报名已撤回'),
  );
const applicant = (r) =>
  `<strong>${esc(r.studentName)}</strong><small>${esc(r.studentNumber)} · ${esc(r.studentMajor)}</small>`;
const subject = (r) => `<strong>${esc(r.title)}</strong><small>${esc(r.teachers)}</small>`;
const statesFilter = [
  'state',
  '全部状态',
  Object.values(appStates).map((s) => s[0]),
  (r) => appStates[r.state][0],
];
pages.mine = async () => {
  state.mine = await api('mine');
  tablePage(
    '我的报名',
    '报名期间可以修改或撤回待审核的志愿。录取后如需退出，请线下联系指导教师。',
    btn('toCatalog', '浏览课题', '', 'secondary', 'book'),
    appliedHere(),
    [
      ['课题与指导教师', subject],
      ['提交时间', (r) => fmt(r.appliedAt)],
      ['状态', status],
      ['说明', 'reason'],
      [
        '操作',
        (r) =>
          `<div class="buttons">${btn('myDetails', '详情', r.id)}${
            r.state === 'Pending' && inWindow(batch(), 'apply')
              ? btn('editApplication', '修改', r.id) + btn('withdraw', '撤回', r.id, 'link red-text')
              : ''
          }</div>`,
      ],
    ],
    {
      filters: [statesFilter],
      placeholder: '搜索课题或教师',
      empty: '本学年暂无报名，去课题广场选择感兴趣的课题',
    },
  );
};
actions.toCatalog = () => go('catalog');
actions.myDetails = (id) => showApplication(byId(state.mine, id), true);
function showApplication(r, own = false) {
  openDialog(
    '报名详情',
    `<h2>${esc(r.title)}</h2><p class="sub">${esc(r.studentName)} · ${esc(r.studentNumber)} · ${esc(r.studentMajor)}</p>${status(r)}
    ${block('个人陈述', esc(r.statement))}${block('报名附件', attachment(r))}
    ${block('最近变更', fmt(r.changedAt) + (r.reason ? '　' + esc(r.reason) : ''))}${own ? '' : `<div class="form-actions">${reviewButtons(r)}</div>`}`,
  );
}
pages.result = async () => {
  state.mine = await api('mine');
  const a = appliedHere().find((r) => r.state === 'Accepted');
  $('#content').innerHTML =
    head('我的毕设', '查看当前学年的录取归属与指导教师。') +
    (a
      ? `<section class="result panel">${pill(a.publishedAt ? '正式结果已公布' : '审核通过 · 待正式公布', 'green')}<h1>${esc(a.title)}</h1>
      <div class="facts">${label('指导教师（主指导在前）', a.teachers)}${label('学年', a.schoolYear)}${label('通过时间', fmt(a.changedAt))}</div>
      <p>如需办理退出，请先与指导教师线下沟通，由指导教师确认办理。</p></section>`
      : `<div class="panel">${empty(batch()?.publishedAt ? '本学年未匹配课题' : '本学年暂无录取结果')}</div>`);
};
actions.newTopic = () => topicForm();
actions.editTopic = (id) => topicForm(byId(state.topics, id));
function topicForm(t) {
  formDialog(
    t ? '编辑课题' : '发布课题',
    field('title', '题目名称', t?.title) +
      `<div class="two">${field('major', '面向专业', t?.major, { max: 80, placeholder: '如 软件工程' })}
      ${field('capacity', '录取名额', t?.capacity || 1, { type: 'number', max: 9999 })}</div>` +
      field('intro', '课题简介', t?.intro, { type: 'textarea', max: 2000 }) +
      field('requirements', '对学生的要求', t?.requirements, { type: 'textarea', max: 1000 }),
    t ? '保存修改' : '发布课题',
    (d) =>
      save(
        'topics/' + (t?.id || 0),
        { ...d, batchId: state.batchId, capacity: Number(d.capacity) },
        t ? '课题已更新' : '课题已发布',
      ),
    { wide: true },
  );
}
// 这里控制审核按钮是否显示。审核请求到达服务端后，还要经过 Need 声明的权限检查和 ForGuide 的课题检查。
function reviewButtons(r) {
  if (r.state === 'Pending' && can('review.decide') && inWindow(batch(), 'review'))
    return btn('accept', '通过', r.id, 'link green-text') + btn('reject', '不通过', r.id, 'link red-text');
  if (r.state === 'Accepted' && can('review.exit')) return btn('release', '办理退出', r.id, 'link red-text');
  return '';
}
async function roster(id) {
  const t = byId(state.topics, id);
  if (!t) {
    $('#content').innerHTML = empty('无法访问该课题') + btn('back', '返回指导课题');
    return;
  }
  state.current = t;
  state.roster = await api(`topics/${id}/roster`);
  const active = !t.publishedAt && t.state !== 'Withdrawn';
  const own = active && t.isLead && can('topic.manage');
  const controls =
    btn('detail', '课题详情', id, 'secondary') +
    btn('team', '指导团队', id, 'secondary', 'team') +
    (own && t.accepted === 0 ? btn('editTopic', '编辑', id, 'secondary') : '') +
    (own ? btn('switchTopic', t.state === 'Open' ? '关闭报名' : '开放报名', id, 'secondary') : '') +
    (own && t.accepted === 0 ? btn('withdrawTopic', '撤回课题', id, 'link red-text') : '');
  $('#content').innerHTML =
    btn('back', '指导课题', '', 'quiet back', 'left') +
    head(t.title, (t.isLead ? '主指导' : '联合指导') + '　' + t.teachers, controls) +
    `<div class="panel"><div class="roster-summary">${pill(...topicState(t))}${label('已录取', t.accepted + ' / ' + t.capacity)}${label('待审核', t.pending)}
      ${label(inWindow(t, 'review') ? '审核进行中' : '审核未开放', fmt(t.reviewStart) + ' 至 ' + fmt(t.reviewEnd))}</div>
      <div id="list"></div></div>`;
  listing(
    $('#list'),
    'roster-' + id,
    state.roster,
    [
      ['报名学生', applicant],
      ['个人陈述', (r) => `<span class="clamp">${esc(r.statement)}</span>`],
      ['提交时间', (r) => fmt(r.appliedAt)],
      ['状态', status],
      ['操作', (r) => `<div class="buttons">${btn('details', '详情', r.id)}${reviewButtons(r)}</div>`],
    ],
    { placeholder: '搜索学号、学生姓名或专业', filters: [statesFilter], empty: '该课题暂时还没有报名' },
  );
}
actions.back = () => go('guiding');
actions.details = (id) => showApplication(byId(state.roster, id));
actions.withdrawTopic = (id) =>
  formDialog(
    '撤回课题',
    `<p>未完成的报名将关闭，待处理邀请将取消。</p>` +
      field('reason', '撤回原因', '', { type: 'textarea', max: 500 }),
    '确认撤回',
    (d) => save(`topics/${id}/state/withdraw`, d, '课题已撤回'),
    { danger: true },
  );
actions.switchTopic = (id) => {
  const close = state.current.state === 'Open';
  confirmAction(
    close ? '关闭报名' : '开放报名',
    close ? '此后将不再接受新报名，已有报名仍可审核。' : '系统仍会校验批次时间和剩余名额。',
    () => save(`topics/${id}/state/${close ? 'close' : 'open'}`, {}, '报名状态已更新'),
    close,
  );
};
actions.accept = (id) =>
  confirmAction(
    '确认通过',
    '通过后将占用一个名额，该生其他待审核志愿会自动失效。',
    () => save(`applications/${id}/review`, { accept: true }, '审核通过，已同步其他志愿'),
    false,
  );
actions.reject = (id) =>
  formDialog(
    '审核不通过',
    field('reason', '理由（选填）', '', { optional: true, type: 'textarea', max: 500 }),
    '确认不通过',
    (d) => save(`applications/${id}/review`, { accept: false, reason: d.reason }, '已记录审核结果'),
    { danger: true },
  );
function release(id, revoke = false) {
  const title = revoke ? '撤销录取' : '办理退出';
  formDialog(
    title,
    field('reason', title + '理由', '', {
      type: 'textarea',
      max: 500,
      placeholder: '请填写具体办理原因，提交后留痕',
    }),
    '下一步',
    (d) =>
      confirmAction(
        '确认' + title,
        `${revoke ? '请确认这是异常录取。' : '请确认已与学生线下沟通。'}将释放名额，并恢复由本次录取导致失效且未公布的其他志愿。办理理由为“${d.reason}”。`,
        () =>
          save(
            `applications/${id}/${revoke ? 'revoke' : 'exit'}`,
            { reason: d.reason, confirmed: true },
            title + '成功',
          ),
      ),
  );
}
actions.release = (id) => release(id);
actions.revoke = (id) => release(id, true);
actions.team = async (id) => {
  const t = state.current;
  const members = await api(`topics/${id}/team`);
  const control = t.isLead && can('team.manage') && !t.publishedAt && t.state !== 'Withdrawn';
  const lines = members
    .map(
      (m) => `<div class="member">${pill(m.isLead ? '主指导' : '联合指导', m.isLead ? 'blue' : 'violet')}
    <strong>${esc(m.name)}</strong><small>${esc(m.number)}</small><div class="buttons">
    ${!m.isLead && control ? btn('transfer', '移交主指导', m.id) + btn('remove', '移除', m.id, 'link red-text') : ''}
    ${!m.isLead && m.id === state.user.id && can('team.join') && !t.publishedAt && t.state !== 'Withdrawn' ? btn('leave', '退出联指', m.id, 'link red-text') : ''}</div></div>`,
    )
    .join('');
  openDialog(
    '指导团队',
    lines + (control ? '<h3 class="division">邀请联合指导教师</h3><div id="teacher-list"></div>' : ''),
    true,
  );
  if (control) {
    const candidates = await api(`topics/${id}/teachers`);
    if (!$('#teacher-list')) return;
    listing(
      $('#teacher-list'),
      'teachers' + id,
      candidates,
      [
        ['教师', 'name'],
        ['工号', 'number'],
        ['专业', 'major'],
        ['操作', (r) => btn('invite', '邀请', r.id)],
      ],
      { limit: 4, placeholder: '搜索教师姓名或工号', empty: '暂无可邀请教师，已邀请的教师不会重复显示' },
    );
  }
};
actions.invite = (teacherId) =>
  save(`topics/${state.current.id}/invite`, { teacherId: Number(teacherId) }, '已发送联合指导邀请');
for (const [op, title, description] of [
  ['transfer', '移交主指导', '对方将成为唯一主指导，你将转为联合指导。'],
  ['remove', '移除联指', '移除后对方将无法访问本题报名数据。'],
  ['leave', '退出联指', '退出后将失去本课题的管理权限。'],
])
  actions[op] = (teacherId) =>
    confirmAction(title, description, () =>
      save(
        `topics/${state.current.id}/team/${op}`,
        { teacherId: Number(teacherId) },
        '指导团队已更新',
        op === 'leave' ? () => go('guiding') : refresh,
      ),
    );
pages.invitations = async () => {
  const text = {
    Pending: '待处理',
    Accepted: '已接受',
    Declined: '已拒绝',
    Promoted: '已接任主指导',
    Removed: '已移除',
    Left: '已退出',
    Cancelled: '已取消',
  };
  tablePage(
    '联合指导邀请',
    '接受后可在指导课题中查看名单、审核报名或办理退出。',
    '',
    (await api('invitations')).filter((r) => r.batchId === state.batchId),
    [
      ['课题', 'title'],
      ['邀请人', 'senderName'],
      ['邀请时间', (r) => fmt(r.sentAt)],
      [
        '状态',
        (r) =>
          pill(text[r.state], r.state === 'Pending' ? 'amber' : r.state === 'Accepted' ? 'green' : 'muted'),
      ],
      [
        '操作',
        (r) =>
          r.state === 'Pending'
            ? `<div class="buttons">${btn('agree', '接受', r.id)}${btn('decline', '拒绝', r.id, 'link red-text')}</div>`
            : '—',
      ],
    ],
  );
};
actions.agree = (id) => save('invitations/' + id, { accept: true }, '已加入指导团队');
actions.decline = (id) =>
  confirmAction('拒绝邀请', '该邀请将标为已拒绝。', () =>
    save('invitations/' + id, { accept: false }, '已拒绝邀请'),
  );
pages.students = async () =>
  tablePage(
    '我指导的学生',
    '仅显示当前学年已通过审核的学生。',
    '',
    await api('students?batchId=' + state.batchId),
    [
      ['学生', applicant],
      ['课题', 'title'],
      ['我的身份', (r) => pill(r.isLead ? '主指导' : '联合指导', r.isLead ? 'blue' : 'violet')],
      ['通过时间', (r) => fmt(r.changedAt)],
      ['操作', (r) => btn('roster', '管理课题', r.topicId)],
    ],
    { placeholder: '搜索学号、姓名或课题' },
  );
