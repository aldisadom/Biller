--liquibase formatted sql

-- changeset Aldis:42
-- comment: Items belong to their seller (BIL-124). items.seller_id comes from the item's customer, and items.customer_id is dropped. items.version is the default version (was the highest version). item_versions.customer_id marks a customer's own-price version; NULL, as for every existing version, is a default. items.customers_only limits an item to the customers in item_customers, where version is the customer's own price, NULL for the default. One transaction: a failure leaves the tables as they were. The rollback gives each item a listed customer, else its seller's first customer, not the old one; it fails while a seller has items and no customers. It first makes each item's default its newest version, so the highest version shows the default price again, and it loses which versions were a customer's own.
ALTER TABLE item_versions
    ADD COLUMN customer_id uuid,
    ADD CONSTRAINT uq_item_versions_item_id_version_customer_id UNIQUE (item_id, version, customer_id);

CREATE TABLE item_customers (
    item_id uuid NOT NULL,
    customer_id uuid NOT NULL,
    version integer,

    PRIMARY KEY (item_id, customer_id),
    CONSTRAINT fk_item_customers_item_id
      FOREIGN KEY (item_id) REFERENCES items(id) ON DELETE CASCADE,
    CONSTRAINT fk_item_customers_customer_id
      FOREIGN KEY (customer_id) REFERENCES customers(id) ON DELETE CASCADE,
    CONSTRAINT fk_item_customers_own_version
      FOREIGN KEY (item_id, version, customer_id) REFERENCES item_versions (item_id, version, customer_id)
);

CREATE INDEX idx_item_customers_customer_id ON item_customers (customer_id);

ALTER TABLE items
    ADD COLUMN seller_id uuid,
    ADD COLUMN version integer,
    ADD COLUMN customers_only boolean NOT NULL DEFAULT false;

UPDATE items i
SET seller_id = c.seller_id,
    version = (SELECT MAX(version) FROM item_versions v WHERE v.item_id = i.id)
FROM customers c
WHERE c.id = i.customer_id;

ALTER TABLE items
    ALTER COLUMN seller_id SET NOT NULL,
    ALTER COLUMN version SET NOT NULL,
    ADD CONSTRAINT fk_items_seller_id
      FOREIGN KEY (seller_id) REFERENCES sellers(id),
    ADD CONSTRAINT fk_items_id_version
      FOREIGN KEY (id, version) REFERENCES item_versions (item_id, version),
    DROP COLUMN customer_id;

CREATE INDEX idx_items_seller_id ON items (seller_id);

-- rollback INSERT INTO item_versions (item_id, version, name, price) SELECT i.id, (SELECT MAX(version) FROM item_versions WHERE item_id = i.id) + 1, v.name, v.price FROM items i JOIN item_versions v ON v.item_id = i.id AND v.version = i.version WHERE i.version < (SELECT MAX(version) FROM item_versions WHERE item_id = i.id);
-- rollback ALTER TABLE items ADD COLUMN customer_id uuid;
-- rollback UPDATE items i SET customer_id = COALESCE((SELECT customer_id FROM item_customers WHERE item_id = i.id ORDER BY customer_id LIMIT 1), (SELECT id FROM customers WHERE seller_id = i.seller_id ORDER BY id LIMIT 1));
-- rollback ALTER TABLE items ALTER COLUMN customer_id SET NOT NULL, ADD CONSTRAINT fk_invoice_customers_id FOREIGN KEY (customer_id) REFERENCES customers(id);
-- rollback CREATE INDEX idx_items_user_id ON items (customer_id);
-- rollback DROP TABLE item_customers;
-- rollback ALTER TABLE items DROP COLUMN seller_id, DROP COLUMN version, DROP COLUMN customers_only;
-- rollback ALTER TABLE item_versions DROP COLUMN customer_id;
