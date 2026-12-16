# Build the PRE-004 schema from the ORIGINAL models (pgvector column rendered as float8[] since the
# extension is unavailable here), then run migration 004 upgrade -> downgrade -> upgrade.
import sys, importlib.util
from sqlalchemy import create_engine, inspect
from sqlalchemy.ext.compiler import compiles
from pgvector.sqlalchemy import Vector
@compiles(Vector, "postgresql")
def _v(t, c, **k): return "float8[]"
from educore.database.models import Base
url = "postgresql+psycopg2://educore:x@localhost/mig"
e = create_engine(url); Base.metadata.create_all(e)
from alembic.migration import MigrationContext
from alembic.operations import Operations
spec = importlib.util.spec_from_file_location("m004", sys.argv[1]); m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m)
def run(fn):
    with e.begin() as cx:
        with Operations.context(MigrationContext.configure(cx)): fn()
def cols(t): return {c["name"] for c in inspect(e).get_columns(t)}
print("pre :", "external_file_id" in cols("documents"))
run(m.upgrade);   print("up  :", sorted(cols("documents") & {"external_tenant_id","external_file_id","idempotency_key","content_sha256","mime_type","source_metadata"}), [u["name"] for u in inspect(e).get_unique_constraints("documents")])
run(m.downgrade); print("down:", "external_file_id" in cols("documents"), "external_tenant_id" in cols("projects"))
run(m.upgrade);   print("re-up ok")
