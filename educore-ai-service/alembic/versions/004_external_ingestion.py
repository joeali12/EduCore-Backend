"""Backend (external) ingestion identity columns.

Revision ID: 004_external_ingestion
Revises: 003_chat_external_consent
"""

from alembic import op
import sqlalchemy as sa


revision = "004_external_ingestion"
down_revision = "003_chat_external_consent"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.add_column("projects", sa.Column("external_tenant_id", sa.String(64), nullable=True))
    op.add_column("projects", sa.Column("external_course_id", sa.String(64), nullable=True))
    op.create_unique_constraint(
        "uq_projects_external_course", "projects", ["external_tenant_id", "external_course_id"]
    )

    op.add_column("documents", sa.Column("external_tenant_id", sa.String(64), nullable=True))
    op.add_column("documents", sa.Column("external_file_id", sa.String(64), nullable=True))
    op.add_column("documents", sa.Column("idempotency_key", sa.String(128), nullable=True))
    op.add_column("documents", sa.Column("content_sha256", sa.String(64), nullable=True))
    op.add_column("documents", sa.Column("mime_type", sa.String(150), nullable=True))
    op.add_column("documents", sa.Column("source_metadata", sa.JSON(), nullable=True))
    op.create_unique_constraint(
        "uq_documents_external_file", "documents", ["external_tenant_id", "external_file_id"]
    )
    op.create_unique_constraint(
        "uq_documents_idempotency", "documents", ["external_tenant_id", "idempotency_key"]
    )


def downgrade() -> None:
    op.drop_constraint("uq_documents_idempotency", "documents", type_="unique")
    op.drop_constraint("uq_documents_external_file", "documents", type_="unique")
    for col in ("source_metadata", "mime_type", "content_sha256", "idempotency_key",
                "external_file_id", "external_tenant_id"):
        op.drop_column("documents", col)
    op.drop_constraint("uq_projects_external_course", "projects", type_="unique")
    op.drop_column("projects", "external_course_id")
    op.drop_column("projects", "external_tenant_id")
