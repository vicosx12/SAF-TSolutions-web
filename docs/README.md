# D406 import foundation
The attached real XML is NOT included. The inspection file contains only structural metadata/counts and SHA-256.

Integration order:
1. Add Domain models, Application sink, Infrastructure parser project references.
2. Apply database/010_d406_core.sql to a clean test database, then the numbered migrations in order (023_d406_declaration.sql is required for Correlations/D300).
3. Implement FirebirdD406ImportSink with batches and one transaction per RunId.
4. Add POST /api/import/d406 multipart endpoint.
5. Run the private contract test with D406_REAL_FILE pointing to the real local XML.

Current parser streams the document with XmlReader and loads only one logical record subtree at a time. DTD is prohibited and XmlResolver is null. It covers the record types present in the inspected ICAS file: Header, Account, Customer, Supplier, TaxTableEntry, UOMTableEntry, Product, GL Transaction/Line, Sales/Purchase Invoice/Line, Payment/Line. Empty sections are retained in the schema plan but do not generate rows.
