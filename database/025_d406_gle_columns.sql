/* GLE page (desktop GeneralLedgerEntries): journal and exchange rate. The import adds these columns automatically. */
ALTER TABLE D406_GL_TRANSACTION ADD JOURNAL_ID VARCHAR(128);
ALTER TABLE D406_GL_LINE ADD EXCHANGE_RATE DECIMAL(18,6);
