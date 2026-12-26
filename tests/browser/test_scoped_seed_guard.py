"""Pure test of the exact optional TEST helper route guard; no live imports."""
import ast
from pathlib import Path
import unittest
from urllib.parse import urlsplit, unquote

source=Path(__file__).with_name('verify_test_scoped_items.py').read_text(encoding='utf-8')
tree=ast.parse(source)
guard=next(n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name=='seed_route_action')
namespace={"urlsplit":urlsplit,"unquote":unquote,"IDENTITY":"identity.fixture.invalid",
           "INVOICE":"invoicing.fixture.invalid","TEST_TABLE":"storage.fixture.invalid"}
exec(compile(ast.Module(body=[guard],type_ignores=[]),'<exact seed guard>','exec'),namespace)
decide=namespace['seed_route_action']
BASE='https://invoicing.fixture.invalid'
ORIGIN=urlsplit('http://127.0.0.1:8765')
OWNER='synthetic-owner'

class SeedRouteGuardTests(unittest.TestCase):
    def setUp(self):
        self.counts={'create':0,'lookup':0}

    def decision(self,url,method='POST',active=True,owner=OWNER):
        return decide(url,method,ORIGIN,owner,active,self.counts)

    def test_storage_and_resource_signature_blocked_in_all_phases(self):
        for phase in (False,True):
            self.assertEqual('legacy-storage',self.decision('https://storage.fixture.invalid/Billee',active=phase))
            self.assertEqual('legacy-storage',self.decision(BASE+'/rsas','GET',phase))
        self.assertEqual({'create':0,'lookup':0},self.counts)

    def test_one_create_then_one_lookup_and_no_other_billee_mutation(self):
        self.assertEqual('unexpected-seed-lookup',self.decision(BASE+'/billees/get'))
        self.assertEqual('allow',self.decision(BASE+'/billees/create','OPTIONS'))
        self.assertEqual('allow',self.decision(BASE+'/billees/create'))
        self.assertEqual('unexpected-billee-command',self.decision(BASE+'/billees/create'))
        self.assertEqual('allow',self.decision(BASE+'/billees/get','OPTIONS'))
        self.assertEqual('allow',self.decision(BASE+'/billees/get'))
        self.assertEqual('unexpected-seed-lookup',self.decision(BASE+'/billees/get'))
        for action in ('create','update','disable'):
            self.assertEqual('unexpected-billee-command',self.decision(BASE+'/billees/'+action,active=False))
        self.assertEqual({'create':1,'lookup':1},self.counts)

    def test_reject_wrong_request_phase_owner_method_or_query(self):
        for kwargs in ({'active':False},{'owner':None},{'method':'GET'}):
            self.assertEqual('unexpected-billee-command',self.decision(BASE+'/billees/create',**kwargs))
        self.assertEqual('unexpected-billee-command',self.decision(BASE+'/billees/create?extra=1'))
        self.assertEqual('unexpected-billee-command',self.decision(BASE+'/BILLEES/CREATE'))
        self.assertEqual({'create':0,'lookup':0},self.counts)

    def test_regular_portal_origin_and_owned_reads_still_allowed(self):
        self.assertEqual('allow',self.decision(BASE+'/billees/get',active=False))
        self.assertEqual('allow',self.decision(BASE+'/invoices',active=False))
        self.assertEqual('allow',self.decision('http://127.0.0.1:8765/login','GET',False))
        self.assertEqual('unexpected-host',self.decision('https://other.fixture.invalid/',active=False))
        self.assertEqual('unexpected-host',self.decision('https://invoicing.fixture.invalid:444/billees/create'))

if __name__=='__main__':
    unittest.main()
