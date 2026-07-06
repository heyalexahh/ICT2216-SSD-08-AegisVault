SELECT
    has_database_privilege('audit_writer', current_database(), 'CONNECT') AS writer_can_connect,
    has_schema_privilege('audit_writer', 'audit', 'USAGE') AS writer_can_use_schema,
    has_table_privilege('audit_writer', 'audit.audit_log', 'INSERT') AS writer_can_insert_logs,
    has_table_privilege('audit_writer', 'audit.audit_log', 'SELECT') AS writer_can_select_logs,
    NOT has_table_privilege('audit_writer', 'audit.audit_log', 'UPDATE') AS writer_cannot_update_logs,
    NOT has_table_privilege('audit_writer', 'audit.audit_log', 'DELETE') AS writer_cannot_delete_logs,
    has_database_privilege('audit_reader', current_database(), 'CONNECT') AS reader_can_connect,
    has_schema_privilege('audit_reader', 'audit', 'USAGE') AS reader_can_use_schema,
    has_table_privilege('audit_reader', 'audit.audit_log', 'SELECT') AS reader_can_select_logs,
    NOT has_table_privilege('audit_reader', 'audit.audit_log', 'INSERT') AS reader_cannot_insert_logs,
    NOT has_table_privilege('audit_reader', 'audit.audit_log', 'UPDATE') AS reader_cannot_update_logs,
    NOT has_table_privilege('audit_reader', 'audit.audit_log', 'DELETE') AS reader_cannot_delete_logs;
