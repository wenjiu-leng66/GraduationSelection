"""用 Python 3.8+ 标准库驱动真实 HTTP 与 SQL Server。仅用于新建的独立演示库。"""
import base64
import io
import json
import sys
import threading
import urllib.request
import urllib.error
import http.cookiejar
import zipfile
import xml.etree.ElementTree as ET
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta

if len(sys.argv)!=3 or sys.argv[2]!='--fresh-demo' or not sys.argv[1].isdigit():
    sys.exit("请先启动独立新库，再运行 python tests/acceptance.py 5297 --fresh-demo")
url='http://127.0.0.1:'+sys.argv[1]+'/api/'
checks=0

class Client:
    def __init__(self, number=None, password='Campus@2026'):
        self.http=urllib.request.build_opener(urllib.request.ProxyHandler({}),
            urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        if number:
            self.call("login",dict(number=number,password=password))

    def call(self,path,body=None,expected=200,raw=False):
        global checks
        req=urllib.request.Request(url+path, None if body is None else json.dumps(body).encode(),
            {"Content-Type":"application/json","X-Selection":"web"})
        try:
            res=self.http.open(req,timeout=25)
        except urllib.error.HTTPError as err:
            res=err
        data=res.read()
        if expected is None:
            return res.status
        assert res.status==expected or (expected==200 and res.status==204), (path,expected,res.status,data[:350])
        checks+=1
        return data if raw else json.loads(data) if data else None

def race(first,second):
    barrier=threading.Barrier(2)
    def run(job):
        client,app=job
        barrier.wait()
        return client.call('applications/%s/review'%app,{'accept':True},None)
    with ThreadPoolExecutor(max_workers=2) as pool:
        results=list(pool.map(run,[first,second]))
        assert sorted(results)==[200,409] or sorted(results)==[204,409],results

def get(rows,idx):
    return next(row for row in rows if row['id']==idx)

def topic(title,cap=1,batch=1):
    return dict(title=title,capacity=cap,batchId=batch,intro='自动化测试课题',major='软件工程',requirements='具备数据库基础')

def apply(client,tid,**more):
    return client.call('topics/%s/apply'%tid,dict(statement='个人陈述',**more))['id']

def action(client,app,suffix,data,expected=200):
    return client.call('applications/%s/%s'%(app,suffix),data,expected)

guest=Client()
guest.call('session',expected=401)
guest.call('login',dict(number='admin',password='wrong'),401)
admin,t1,t2,t3,s1,s3,s5,s8=map(Client,['admin','T001','T002','T003','S001','S003','S005','S008'])
session=admin.call('session')
assert session['demo'] and len(session['batches'])==1 and len(admin.call('users'))==12, '请使用全新的演示库'
s1.call('users',expected=403)
t3.call('topics/1/roster',expected=403)
assert all(x['isLead'] is not None for x in t3.call('topics?batchId=1'))
s1.call('topics/2/apply',{'statement':'申请'},409)
s1.call('topics/8/apply',{'statement':'申请'},409)
s1.call('topics/0',topic('违规发布'),403)
t1.call('topics/0',topic('名额错误',0),400)
print('PASS 01 认证、数据范围、满额、提前关闭、校验')

a=t1.call('topics/0',topic('并发 A'))['id']
b=t2.call('topics/0',topic('并发 B'))['id']
t2.call('topics/%d'%a,topic('越权编辑'),403)
t1.call('topics/%d'%a,topic('并发 A 更新'))
t1.call('topics/%d/state/close'%a,{})
s1.call('topics/%d/apply'%a,{'statement':'申请'},409)
t1.call('topics/%d/state/open'%a,{})
s1.call('topics/%d/apply'%a,dict(statement='材料',fileName='a.pdf',fileData='AAAA'),400)
pdf=b'%PDF-1.7\n%%EOF'
x=apply(s1,a,fileName='resume.pdf',fileData=base64.b64encode(pdf).decode())
assert t1.call('applications/%s/file'%x,raw=True)==pdf
t2.call('applications/%s/file'%x,expected=403)
s5.call('applications/%s/file'%x,expected=403)
action(s1,x,'edit',{'statement':'已修改陈述'})
assert get(t1.call('topics/%s/roster'%a),x)['statement']=='已修改陈述'
s1.call('topics/%d/apply'%a,dict(statement='再报名'),409)
y=apply(s1,b)
w=apply(s1,6)
s1.call('topics/7/apply',dict(statement='超上限'),409)
action(s1,w,'withdraw',{})
action(s1,w,'withdraw',{},409)
action(t3,x,'review',{'accept':True},403)
print('PASS 02 课题、附件授权、事务回滚、志愿上限和撤回')

race((t1,x),(t2,y))
mine=s1.call('mine')
winner=next(r for r in mine if r['state']=='Accepted')
loser=next(r for r in mine if r['state']=='Invalid')
assert loser['invalidatedBy']==winner['id'] and loser['reason']=='已被其他课题录取'
assert get(mine,w)['state']=='Withdrawn'
s1.call('topics/7/apply',dict(statement='录取后报名'),409)
c,d=(t1,t2) if winner['id']==x else (t2,t1)
win=winner['id']
tid=winner['topicId']
c.call('topics/%s'%tid,topic('修改已录取'),409)
c.call('topics/%s/state/withdraw'%tid,dict(reason='撤回'),409)
action(s1,win,'exit',dict(reason='测试',confirmed=True),403)
action(s1,win,'withdraw',{},409)
action(d,win,'exit',dict(reason='测试',confirmed=True),403)
action(c,win,'exit',dict(reason=''),400)
action(c,win,'exit',dict(confirmed=True,reason=''),400)
action(c,win,'exit',dict(confirmed=True,reason='线下已确认'))
mine=s1.call('mine')
assert get(mine,loser['id'])['state']=='Pending' and get(mine,w)['state']=='Withdrawn'
assert get(admin.call('exits?batchId=1'),win)['reason']=='线下已确认'
action(d,loser['id'],'review',dict(accept=False,reason='方向不符'))
print('PASS 03 同一学生并发录取、精确失效与恢复、退出确认、拒绝')

assert len(t1.call('topics/%d/teachers'%a))==2
assert t1.call('topics/%d/teachers?q=T003'%a)[0]['number']=='T003'
t1.call('topics/%d/invite'%a,dict(teacherId=4))
invite=t3.call('invitations')[0]['id']
t2.call('invitations/%d'%invite,dict(accept=True),403)
t3.call('invitations/%d'%invite,dict(accept=False))
t1.call('topics/%d/invite'%a,dict(teacherId=4))
invite=t3.call('invitations')[0]['id']
t3.call('invitations/%d'%invite,dict(accept=True))
t3.call('topics/%d/invite'%a,dict(teacherId=3),403)
t3.call('topics/%d/team/transfer'%a,dict(teacherId=4),403)
u=apply(s5,a)
v=apply(s8,a)
race((t1,u),(t3,v))
roster=t3.call('topics/%s/roster'%a)
won=next(r for r in roster if r['state']=='Accepted')
assert len([r for r in roster if r['state']=='Accepted'])==1
assert get(t3.call('students?batchId=1'),won['id'])['isLead'] is False
action(t3,won['id'],'exit',dict(reason='已确认',confirmed=True))
pending=next(r for r in roster if r['state']=='Pending')
action(t3,pending['id'],'review',dict(accept=True))
action(admin,pending['id'],'revoke',dict(reason='异常纠正',confirmed=True))
t1.call('topics/%s/team/transfer'%a,dict(teacherId=4))
assert [r['id'] for r in t3.call('topics/%s/team'%a) if r['isLead']]==[4]
t1.call('topics/%s/team/leave'%a,dict(teacherId=2))
t1.call('topics/%s/roster'%a,expected=403)
t3.call('topics/%s/state/withdraw'%a,dict(reason='取消研究计划'))
print('PASS 04 联指邀请、拒绝、协同抢最后名额、撤销、主指导移交、退出联指')

role=admin.call('roles/0',dict(name='教学观察员',note='动态授权'))['id']
point=next(p for p in admin.call('permissions') if p['code']=='catalog.read')
admin.call('roles/%s/permissions'%role,dict(ids=[point['id']]))
uid=admin.call('users',dict(name='测试观察员',number='QA01',password='Demo#12345',roleIds=[role]))['id']
qa=Client('QA01','Demo#12345')
qa.call('topics?batchId=1')
qa.call('users',expected=403)
admin.call('users/%s/roles'%uid,dict(ids=[]))
qa.call('topics?batchId=1',expected=403)
admin.call('users/%s/reset'%uid,dict(password='New#2026'))
qa.call('session',expected=401)
qa=Client('QA01','New#2026')
qa.call('password',dict(oldPassword='New#2026',password='Next#2026'))
qa.call('session',expected=401)
qa=Client('QA01','Next#2026')
admin.call('users/%s/enabled'%uid,dict(enabled=False))
qa.call('session',expected=401)
admin.call('roles/%s/delete'%role,{})
admin.call('users/4/enabled',dict(enabled=False))
t3.call('session',expected=401)
admin.call('users/4/enabled',dict(enabled=True))
print('PASS 05 动态角色、即时回收权限、重置和修改密码、停用失效')

now=datetime.fromisoformat(session['now'][:19])
date=lambda n:(now+timedelta(days=n)).isoformat()
period=dict(schoolYear=2111,applyStart=date(1),applyEnd=date(3),reviewStart=date(4),reviewEnd=date(5),maxChoices=1,isOpen=True)
bid=admin.call('batches/0',period)['id']
new=t1.call('topics/0',topic('时段检查',1,bid))['id']
path='topics/%s/apply'%new
s1.call(path,dict(statement='未开始'),409)
period['applyStart']=date(-2)
admin.call('batches/%s'%bid,period)
admin.call('batches/%s/toggle'%bid,dict(enabled=False))
s1.call(path,dict(statement='已关闭'),409)
admin.call('batches/%s/toggle'%bid,dict(enabled=True))
pending=apply(s1,new)
action(t1,pending,'review',dict(accept=True),409)
admin.call('batches/%s/publish'%bid,{},409)
period.update(applyStart=date(-5),applyEnd=date(-3),reviewStart=date(-2),reviewEnd=date(-1))
admin.call('batches/%s'%bid,period)
admin.call('batches/%s/publish'%bid,{})
assert get(s1.call('mine'),pending)['state']=='Rejected'
report=admin.call('reports?batchId=1')
assert report['applications']>=7 and report['missing']
book=zipfile.ZipFile(io.BytesIO(admin.call('export?batchId=1',raw=True)))
for f in book.namelist():
    ET.fromstring(book.read(f))
assert '林晓禾' in book.read('xl/worksheets/sheet1.xml').decode()
assert any(r['action']=='办理退出' for r in admin.call('logs'))
s1.call('logout',{})
s1.call('mine',expected=401)
print('PASS 06 双时间窗、批次开关、结果发布、统计、Excel 与日志')
print('OK: %d HTTP assertions + 2 races'%checks)
