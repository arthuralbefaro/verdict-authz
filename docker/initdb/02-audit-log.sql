CREATE SCHEMA audit;

CREATE TABLE audit.decision_records (
    decision_id uuid NOT NULL PRIMARY KEY,
    tenant_id uuid NOT NULL,
    subject character varying(200) NOT NULL,
    action character varying(200) NOT NULL,
    resource_type character varying(200) NOT NULL,
    allowed boolean NOT NULL,
    reason character varying(100) NOT NULL,
    decided_at timestamp with time zone NOT NULL
);

ALTER TABLE audit.decision_records ENABLE ROW LEVEL SECURITY;

CREATE POLICY tenant_isolation ON audit.decision_records
    USING (tenant_id = NULLIF(current_setting('verdict.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('verdict.tenant_id', true), '')::uuid);

CREATE FUNCTION audit.reject_mutation() RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION 'audit.decision_records is append-only';
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER decision_records_immutable
    BEFORE UPDATE OR DELETE ON audit.decision_records
    FOR EACH ROW EXECUTE FUNCTION audit.reject_mutation();

GRANT USAGE ON SCHEMA audit TO verdict_app;
GRANT INSERT, SELECT ON audit.decision_records TO verdict_app;
