/* MasterFiles elements kept field by field (AnalysisTypeTable, MovementTypeTable, PhysicalStock, Owners, Assets, TaxCodeDetails).
   The import creates this table automatically when it is missing. FIELDS is a JSON array of [name, value] pairs. */
CREATE TABLE D406_MASTER_RECORD (
    ID CHAR(36) NOT NULL PRIMARY KEY,
    RUN_ID CHAR(36) NOT NULL,
    SOURCE_ORDINAL BIGINT NOT NULL,
    KIND VARCHAR(32) NOT NULL,
    FIELDS BLOB SUB_TYPE TEXT CHARACTER SET UTF8 NOT NULL,
    CONSTRAINT UQ_D406_MASTER_RECORD UNIQUE (RUN_ID, SOURCE_ORDINAL)
);
CREATE INDEX IX_D406_MASTER_RECORD_KIND ON D406_MASTER_RECORD (RUN_ID, KIND);
