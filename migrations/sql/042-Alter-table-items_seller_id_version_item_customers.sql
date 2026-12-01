--liquibase formatted sql

-- changeset Aldis:42
-- comment: Items belong to their seller (BIL-124). items.seller_id comes from the item's customer, and items.customer_id is dropped. items.version is the item's current version, the highest. items.customers_only limits an item to the customers listed in item_customers. item_customer_prices holds a customer's own price at a version of the item; the name is that version's. One transaction: a failure leaves the tables as they were. The rollback gives each item a listed customer, else its seller's first customer, not the old one; it fails while a seller has items and no customers. It drops the customer prices, so an invoice that showed one shows its version's price.
CREATE TABLE item_customers (
    item_id uuid NOT NULL,
    customer_id uuid NOT NULL,

    PRIMARY KEY (item_id, customer_id),
    CONSTRAINT fk_item_customers_item_id
      FOREIGN KEY (item_id) REFERENCES items(id) ON DELETE CASCADE,
    CONSTRAINT fk_item_customers_customer_id
      FOREIGN KEY (customer_id) REFERENCES customers(id) ON DELETE CASCADE
);

CREATE INDEX idx_item_customers_customer_id ON item_customers (customer_id);

CREATE TABLE item_customer_prices (
    item_id uuid NOT NULL,
    version integer NOT NULL,
    customer_id uuid NOT NULL,
    price numeric NOT NULL,

    PRIMARY KEY (item_id, version, customer_id),
    CONSTRAINT fk_item_customer_prices_item_id_version
      FOREIGN KEY (item_id, version) REFERENCES item_versions (item_id, version) ON DELETE CASCADE,
    CONSTRAINT fk_item_customer_prices_customer_id
      FOREIGN KEY (customer_id) REFERENCES customers(id) ON DELETE CASCADE
);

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

-- rollback ALTER TABLE items ADD COLUMN customer_id uuid;
-- rollback UPDATE items i SET customer_id = COALESCE((SELECT customer_id FROM item_customers WHERE item_id = i.id ORDER BY customer_id LIMIT 1), (SELECT id FROM customers WHERE seller_id = i.seller_id ORDER BY id LIMIT 1));
-- rollback ALTER TABLE items ALTER COLUMN customer_id SET NOT NULL, ADD CONSTRAINT fk_invoice_customers_id FOREIGN KEY (customer_id) REFERENCES customers(id);
-- rollback CREATE INDEX idx_items_user_id ON items (customer_id);
-- rollback DROP TABLE item_customer_prices;
-- rollback DROP TABLE item_customers;
-- rollback ALTER TABLE items DROP COLUMN seller_id, DROP COLUMN version, DROP COLUMN customers_only;
