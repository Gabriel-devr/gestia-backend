-- Prepara um banco novo: schemas, papel da API e permissões.
--
-- Rode uma vez por banco, antes da primeira migration, com o mesmo papel que vai aplicar as
-- migrations: as permissões padrão valem só para as tabelas que esse papel criar. Rodar de novo não
-- causa efeito.
--
-- Rodar só depois das migrations não dá acesso às tabelas que já existem. Nesse caso, recrie o banco
-- ou dê as permissões à mão: SELECT, INSERT, UPDATE e DELETE em cada tabela, menos em "LogAuditoria",
-- que recebe só SELECT e INSERT, e em "__EFMigrationsHistory", que não recebe nenhuma.
--
-- O papel nasce sem senha e, por isso, sem conseguir entrar. Defina-a à parte:
--   ALTER ROLE gestia_app PASSWORD '...';

CREATE SCHEMA IF NOT EXISTS gestia;
CREATE SCHEMA IF NOT EXISTS extensions;

DO $$
DECLARE
  papel text;
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'gestia_app') THEN
    CREATE ROLE gestia_app LOGIN;
  END IF;

  -- Papéis da API de dados do Supabase. Em outros servidores eles não existem.
  FOR papel IN
    SELECT rolname FROM pg_roles WHERE rolname IN ('anon', 'authenticated', 'service_role')
  LOOP
    EXECUTE format('REVOKE ALL ON SCHEMA gestia FROM %I', papel);
    EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA gestia FROM %I', papel);
  END LOOP;
END $$;

ALTER ROLE gestia_app SET search_path = gestia, extensions;

REVOKE ALL ON SCHEMA gestia FROM PUBLIC;
GRANT USAGE ON SCHEMA gestia, extensions TO gestia_app;

-- Sem FOR ROLE: vale para as tabelas que o papel desta conexão criar depois.
ALTER DEFAULT PRIVILEGES IN SCHEMA gestia
  GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO gestia_app;

DO $$
BEGIN
  IF NOT has_schema_privilege('gestia_app', 'extensions', 'USAGE') THEN
    RAISE EXCEPTION 'gestia_app não acessa o schema extensions';
  END IF;
END $$;
