-- Fictitious users for trying the filters and the AI search. Run it against the local database only,
-- through the "seed" service of compose.yaml (docker compose run --rm seed) or directly with psql:
--   docker compose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1' < backend/scripts/seed-users.sql
--
-- Every seeded e-mail ends in ".seed.test", so running the script again replaces only the seeded users,
-- and they can be removed with: DELETE FROM users WHERE email LIKE '%.seed.test';
--
-- The data is deterministic (no random()): the same run always produces the same users.
-- - 10,000 users with accented names and valid CPFs;
-- - four e-mail domains, and every 25th e-mail with an underscore, to check that "_" is matched literally;
-- - about 25% inactive;
-- - creation dates from 2025-06-01 to 2026-11-30 in Brasília time. One user in five is created between 21:00
--   and 00:59 in Brasília (00:00 to 03:59 UTC), where the day in Brasília differs from the day in UTC.

BEGIN;

DELETE FROM users WHERE email LIKE '%.seed.test';

-- A stable number from 0 to 4,294,967,295 for each user and purpose.
CREATE FUNCTION pg_temp.seed_hash(i integer, purpose text) RETURNS bigint
LANGUAGE sql IMMUTABLE AS $$
    SELECT ('x' || substr(md5(i::text || ':' || purpose), 1, 8))::bit(32)::bigint
$$;

-- Appends the two check digits to a nine-digit base, as the CPF rules require.
CREATE FUNCTION pg_temp.seed_cpf(base bigint) RETURNS text
LANGUAGE plpgsql IMMUTABLE AS $$
DECLARE
    digits text := lpad(base::text, 9, '0');
    total integer := 0;
    first_digit integer;
    second_digit integer;
BEGIN
    FOR k IN 1..9 LOOP
        total := total + substr(digits, k, 1)::integer * (11 - k);
    END LOOP;
    first_digit := CASE WHEN total % 11 < 2 THEN 0 ELSE 11 - total % 11 END;

    total := first_digit * 2;
    FOR k IN 1..9 LOOP
        total := total + substr(digits, k, 1)::integer * (12 - k);
    END LOOP;
    second_digit := CASE WHEN total % 11 < 2 THEN 0 ELSE 11 - total % 11 END;

    RETURN digits || first_digit || second_digit;
END
$$;

WITH
first_names(name, slug) AS (
    SELECT * FROM unnest(
        ARRAY['João', 'Maria', 'Ana', 'José', 'Paula', 'Carla', 'Lucas', 'Pedro', 'Mariana', 'Beatriz',
              'Gabriel', 'Rafael', 'Fernanda', 'Juliana', 'Camila', 'Bruno', 'Thiago', 'Larissa', 'Letícia', 'André',
              'Márcio', 'Cláudia', 'Sérgio', 'Vitória', 'Antônio', 'Renata', 'Diego', 'Patrícia', 'Rodrigo', 'Aline'],
        ARRAY['joao', 'maria', 'ana', 'jose', 'paula', 'carla', 'lucas', 'pedro', 'mariana', 'beatriz',
              'gabriel', 'rafael', 'fernanda', 'juliana', 'camila', 'bruno', 'thiago', 'larissa', 'leticia', 'andre',
              'marcio', 'claudia', 'sergio', 'vitoria', 'antonio', 'renata', 'diego', 'patricia', 'rodrigo', 'aline'])
),
last_names(name, slug) AS (
    SELECT * FROM unnest(
        ARRAY['Silva', 'Santos', 'Oliveira', 'Souza', 'Rodrigues', 'Ferreira', 'Alves', 'Pereira', 'Lima', 'Gomes',
              'Costa', 'Ribeiro', 'Martins', 'Carvalho', 'Araújo', 'Melo', 'Barbosa', 'Rocha', 'Dias', 'Nascimento',
              'Andrade', 'Moreira', 'Nunes', 'Marques', 'Machado', 'Mendes', 'Freitas', 'Cardoso', 'Teixeira', 'Conceição'],
        ARRAY['silva', 'santos', 'oliveira', 'souza', 'rodrigues', 'ferreira', 'alves', 'pereira', 'lima', 'gomes',
              'costa', 'ribeiro', 'martins', 'carvalho', 'araujo', 'melo', 'barbosa', 'rocha', 'dias', 'nascimento',
              'andrade', 'moreira', 'nunes', 'marques', 'machado', 'mendes', 'freitas', 'cardoso', 'teixeira', 'conceicao'])
),
first_list AS (SELECT array_agg(name) AS names, array_agg(slug) AS slugs FROM first_names),
last_list AS (SELECT array_agg(name) AS names, array_agg(slug) AS slugs FROM last_names),
seeds AS (
    SELECT
        i,
        1 + pg_temp.seed_hash(i, 'first') % 30 AS first_index,
        1 + pg_temp.seed_hash(i, 'last') % 30 AS last_index,
        1 + pg_temp.seed_hash(i, 'middle') % 30 AS middle_index,
        pg_temp.seed_hash(i, 'middle') % 3 = 0 AS has_middle,
        (ARRAY['acme.seed.test', 'acme.seed.test', 'acme.seed.test', 'acme.seed.test',
               'parceiro.seed.test', 'parceiro.seed.test', 'loja.seed.test', 'loja.seed.test',
               'empresa.seed.test', 'empresa.seed.test'])[1 + pg_temp.seed_hash(i, 'domain') % 10] AS domain,
        CASE WHEN pg_temp.seed_hash(i, 'status') % 4 = 0 THEN 'inactive' ELSE 'active' END AS status,
        -- About 5% managers, 15% buyers and 80% sellers; never master. Seeded users have no login account.
        CASE
            WHEN pg_temp.seed_hash(i, 'profile') % 20 = 0 THEN 'manager'
            WHEN pg_temp.seed_hash(i, 'profile') % 20 < 4 THEN 'buyer'
            ELSE 'seller'
        END AS profile,
        -- Midnight in Brasília (UTC-3) on 2025-06-01, plus a day from 0 to 546 and a time of day.
        timestamptz '2025-06-01 03:00:00+00'
            + (pg_temp.seed_hash(i, 'day') % 547) * interval '1 day'
            + CASE
                  -- 21:00 to 00:59 in Brasília: the hours in which the UTC day is already the next one.
                  WHEN i % 5 = 0 THEN (75600 + pg_temp.seed_hash(i, 'time') % 14400) * interval '1 second'
                  ELSE (pg_temp.seed_hash(i, 'time') % 86400) * interval '1 second'
              END AS created_at,
        -- 7919 is prime, so each i gets a different nine-digit base.
        (123456 + i::bigint * 7919) % 1000000000 AS cpf_base
    FROM generate_series(1, 10000) AS i
)
INSERT INTO users (full_name, email, cpf, created_at, status, profile)
SELECT
    f.names[s.first_index]
        || CASE WHEN s.has_middle THEN ' ' || l.names[s.middle_index] ELSE '' END
        || ' ' || l.names[s.last_index],
    f.slugs[s.first_index]
        || CASE WHEN s.i % 25 = 0 THEN '_' ELSE '.' END
        || l.slugs[s.last_index] || s.i
        || '@' || s.domain,
    pg_temp.seed_cpf(s.cpf_base),
    s.created_at,
    s.status,
    s.profile
FROM seeds AS s
CROSS JOIN first_list AS f
CROSS JOIN last_list AS l
WHERE pg_temp.seed_cpf(s.cpf_base) !~ '^(\d)\1{10}$'
-- Skips a seeded CPF that happens to match a user who already exists.
ON CONFLICT DO NOTHING;

COMMIT;

SELECT
    count(*) AS seeded_users,
    count(*) FILTER (WHERE status = 'inactive') AS inactive,
    count(*) FILTER (WHERE (created_at AT TIME ZONE 'America/Sao_Paulo')::date <> (created_at AT TIME ZONE 'UTC')::date)
        AS days_differ_between_brasilia_and_utc,
    min(created_at) AS first_created_at,
    max(created_at) AS last_created_at
FROM users
WHERE email LIKE '%.seed.test';
