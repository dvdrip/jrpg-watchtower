-- Creates or updates tavern_app, the login for the API and the worker. Runs again on every start.
-- The first line stops the script if the database is missing.
USE TavernBoard;

IF SUSER_ID(N'tavern_app') IS NULL
    CREATE LOGIN tavern_app WITH PASSWORD = N'$(APP_PASSWORD)', DEFAULT_DATABASE = TavernBoard;
-- Only when it changed, because a password policy can refuse a password that was used before.
ELSE IF PWDCOMPARE(N'$(APP_PASSWORD)', CAST(LOGINPROPERTY(N'tavern_app', 'PasswordHash') AS varbinary(256))) = 0
    ALTER LOGIN tavern_app WITH PASSWORD = N'$(APP_PASSWORD)';

IF USER_ID(N'tavern_app') IS NULL
    CREATE USER tavern_app FOR LOGIN tavern_app;
ELSE
    ALTER USER tavern_app WITH LOGIN = tavern_app;

-- The app's own tables. The migrations change them as sa.
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::dbo TO tavern_app;

-- Hangfire creates and updates its own tables when the worker starts. Creating a table needs
-- both rights: CREATE TABLE in the database, and owning the schema it goes into.
IF SCHEMA_ID(N'HangFire') IS NULL
    EXEC (N'CREATE SCHEMA HangFire');
ALTER AUTHORIZATION ON SCHEMA::HangFire TO tavern_app;
GRANT CREATE TABLE TO tavern_app;
