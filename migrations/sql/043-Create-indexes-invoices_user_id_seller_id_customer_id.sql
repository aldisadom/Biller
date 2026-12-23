--liquibase formatted sql

-- changeset Aldis:43
-- comment: Indexes on the invoices columns the invoice list filters by and that the user, seller and customer foreign keys check on delete. 026 dropped the invoices table that had idx_invoices_customer_id and created none.
CREATE INDEX idx_invoices_user_id ON invoices (user_id);
CREATE INDEX idx_invoices_seller_id ON invoices (seller_id);
CREATE INDEX idx_invoices_customer_id ON invoices (customer_id);

-- rollback DROP INDEX idx_invoices_customer_id;
-- rollback DROP INDEX idx_invoices_seller_id;
-- rollback DROP INDEX idx_invoices_user_id;
