# API restrictions

What each endpoint refuses because of saved data or Biller's own rules. Input checks (required
fields, formats, number ranges) are left out: the validators in `src/Validators` have them. Every
update and delete also gets 404 for an id that doesn't exist.

| Endpoint | Restriction |
|---|---|
| `POST /users/Login` | 401 when the email and password don't match a user |
| `POST /users` | 400 when the email is already used |
| `DELETE /users/{id}` | 400 while the user has sellers or permissions |
| `POST /sellers` | 400 when the user doesn't exist |
| `DELETE /sellers/{id}` | 400 while the seller has customers, series, items or invoices |
| `POST /series` | 404 when the seller doesn't exist; 400 when it already has a series with that name |
| `PUT /series` | 400 when another series of the seller has that name, the next number isn't above the series' highest invoice number, or the name changes while the series has invoices |
| `DELETE /series/{id}` | 400 while customers or invoices use the series |
| `POST /customers` | 400 when the seller or series doesn't exist, or the series isn't the seller's |
| `PUT /customers` | 400 when the series doesn't exist, isn't the customer's seller's, or changes while the customer has invoices |
| `DELETE /customers/{id}` | 400 while the customer has invoices |
| `POST /items` | 400 when the seller doesn't exist |
| `PUT /items/{id}/customers/{customerId}` | 400 when the customer isn't the item's seller's, already has an override at the current version, or has an invoice on the current version (both setting and removing the override) |
| `DELETE /items/{id}/customers/{customerId}` | 400 while any invoice of the customer uses the item, at any version |
| `DELETE /items/{id}` | 400 while any invoice uses the item |
| `POST /invoices` | 404 when the user doesn't exist; 400 when the seller isn't the user's, the customer isn't the seller's, an item isn't the seller's or is customers-only without the customer listed, a version doesn't exist, or the customer's series has no numbers left |
| `PUT /invoices` | 400 when the seller or customer changes, or on the same item and version checks as `POST /invoices` |
| `PUT /invoices/update_status` | 400 for "OverDue", which only Biller sets |
