using Microsoft.Data.Sqlite;

namespace Atrament.Core;

internal static class Schema
{
    internal const int ApplicationId = 0x4154524D;
    internal static readonly string[] Migrations =
    [
        """
        CREATE TABLE workspace(
            singleton INTEGER PRIMARY KEY CHECK(singleton=1),
            id TEXT NOT NULL UNIQUE,
            name TEXT NOT NULL CHECK(length(trim(name))>0)
        ) STRICT;
        CREATE TABLE pages(
            id TEXT PRIMARY KEY,
            title TEXT NOT NULL,
            parent TEXT REFERENCES pages(id) CHECK(parent<>id),
            revision INTEGER NOT NULL CHECK(revision>0),
            modified INTEGER NOT NULL
        ) STRICT;
        CREATE TABLE blocks(
            id TEXT PRIMARY KEY,
            page TEXT NOT NULL REFERENCES pages(id) ON DELETE CASCADE,
            position INTEGER NOT NULL CHECK(position>=0),
            kind TEXT NOT NULL,
            content TEXT NOT NULL,
            done INTEGER NOT NULL CHECK(done IN (0,1)),
            UNIQUE(page,position)
        ) STRICT;
        """,
        """
        ALTER TABLE pages ADD COLUMN starred INTEGER NOT NULL DEFAULT 0 CHECK(starred IN (0,1));
        ALTER TABLE pages ADD COLUMN trashed INTEGER NOT NULL DEFAULT 0 CHECK(trashed IN (0,1));
        CREATE INDEX page_order ON pages(trashed,modified DESC);
        CREATE INDEX page_parent ON pages(parent);
        """,
        """
        ALTER TABLE blocks ADD COLUMN styles TEXT;
        CREATE TRIGGER page_cycle BEFORE UPDATE OF parent ON pages
        WHEN NEW.parent IS NOT NULL
        BEGIN
            SELECT RAISE(ABORT,'Circular page hierarchy')
            WHERE EXISTS (
                WITH RECURSIVE ancestors(id) AS (
                    SELECT NEW.parent UNION SELECT pages.parent FROM pages JOIN ancestors ON pages.id=ancestors.id
                ) SELECT 1 FROM ancestors WHERE id=NEW.id
            );
        END;
        """,
        """
        CREATE TABLE assets(
            hash TEXT PRIMARY KEY CHECK(length(hash)=64),
            data BLOB NOT NULL CHECK(length(data)<=16777216)
        ) STRICT;
        ALTER TABLE blocks ADD COLUMN asset TEXT REFERENCES assets(hash);
        """,
        """
        ALTER TABLE workspace ADD COLUMN profile TEXT NOT NULL DEFAULT 'Personal';
        ALTER TABLE workspace ADD COLUMN modules INTEGER NOT NULL DEFAULT 3;
        CREATE TABLE details(
            page TEXT PRIMARY KEY REFERENCES pages(id),
            kind TEXT NOT NULL, aliases TEXT NOT NULL, categories TEXT NOT NULL, canon TEXT NOT NULL
        ) STRICT;
        CREATE INDEX entity_types ON details(kind);
        CREATE TABLE facts(
            id TEXT PRIMARY KEY, owner TEXT NOT NULL REFERENCES pages(id),
            name TEXT NOT NULL, value TEXT NOT NULL, type TEXT NOT NULL,
            target TEXT REFERENCES pages(id), inverse TEXT NOT NULL, since INTEGER, until INTEGER,
            source TEXT NOT NULL, perspective TEXT NOT NULL, canon TEXT NOT NULL,
            CHECK(since IS NULL OR until IS NULL OR since<=until)
        ) STRICT;
        CREATE INDEX facts_forward ON facts(owner,name);
        CREATE INDEX facts_reverse ON facts(target,name);
        CREATE TABLE detail_history(
            page TEXT NOT NULL REFERENCES pages(id),revision INTEGER NOT NULL,
            recorded TEXT NOT NULL,snapshot TEXT NOT NULL,PRIMARY KEY(page,revision)
        ) STRICT;
        """,
        """
        ALTER TABLE details ADD COLUMN world TEXT;
        ALTER TABLE details ADD COLUMN anchor TEXT REFERENCES pages(id);
        CREATE INDEX relative_events ON details(anchor);
        ALTER TABLE facts ADD COLUMN binding TEXT;
        CREATE TABLE scenarios(
            id TEXT PRIMARY KEY, name TEXT NOT NULL UNIQUE, created TEXT NOT NULL
        ) STRICT;
        CREATE TABLE overrides(
            scenario TEXT REFERENCES scenarios(id), page TEXT REFERENCES pages(id),
            baseline TEXT NOT NULL, proposed TEXT NOT NULL,
            PRIMARY KEY(scenario,page)
        ) STRICT;
        CREATE TABLE redirects(
            retired TEXT PRIMARY KEY REFERENCES pages(id), retained TEXT NOT NULL REFERENCES pages(id),
            CHECK(retired<>retained)
        ) STRICT;
        CREATE TABLE block_redirects(
            retired TEXT PRIMARY KEY, retained TEXT NOT NULL, CHECK(retired<>retained)
        ) STRICT;
        UPDATE workspace SET modules=modules|32 WHERE profile='Worldbuilding';
        """,
        """
        CREATE TABLE worlds(id TEXT PRIMARY KEY,name TEXT NOT NULL UNIQUE) STRICT;
        INSERT INTO worlds VALUES('main','');
        ALTER TABLE workspace ADD COLUMN active_world TEXT NOT NULL DEFAULT 'main';
        ALTER TABLE pages ADD COLUMN space TEXT NOT NULL DEFAULT 'main';
        ALTER TABLE scenarios ADD COLUMN space TEXT NOT NULL DEFAULT 'main';
        CREATE INDEX world_pages ON pages(space,trashed,modified DESC);
        ALTER TABLE details ADD COLUMN design TEXT;
        CREATE TABLE layouts(space TEXT REFERENCES worlds(id), name TEXT NOT NULL, data TEXT NOT NULL,
            PRIMARY KEY(space,name)) STRICT;
        CREATE TABLE revisions(page TEXT REFERENCES pages(id), revision INTEGER, recorded TEXT NOT NULL,
            snapshot TEXT NOT NULL, PRIMARY KEY(page,revision)) STRICT;
        CREATE TABLE annotations(id TEXT PRIMARY KEY, page TEXT REFERENCES pages(id),block TEXT, quote TEXT NOT NULL,
            note TEXT NOT NULL, recorded TEXT NOT NULL, resolved INTEGER NOT NULL DEFAULT 0) STRICT;
        CREATE INDEX notes_by_page ON annotations(page);
        """,
        """
        CREATE TABLE text_links(
            block TEXT NOT NULL REFERENCES blocks(id) ON DELETE CASCADE,
            start INTEGER NOT NULL CHECK(start>=0), length INTEGER NOT NULL CHECK(length>0),
            target TEXT NOT NULL REFERENCES pages(id), PRIMARY KEY(block,start)
        ) STRICT;
        CREATE INDEX text_links_target ON text_links(target);
        """,
        """
        ALTER TABLE pages ADD COLUMN locked INTEGER NOT NULL DEFAULT 0 CHECK(locked IN (0,1));
        ALTER TABLE pages ADD COLUMN ordering INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE text_links ADD COLUMN destination TEXT;
        ALTER TABLE text_links ADD COLUMN locator TEXT NOT NULL DEFAULT '';
        CREATE INDEX link_destinations ON text_links(destination);
        ALTER TABLE blocks ADD COLUMN urls TEXT;
        CREATE TABLE pdf_marks(
          id TEXT PRIMARY KEY, block TEXT NOT NULL, number INTEGER NOT NULL CHECK(number>=1),
          kind TEXT NOT NULL, x REAL NOT NULL, y REAL NOT NULL, width REAL NOT NULL, height REAL NOT NULL,
          note TEXT NOT NULL, quote TEXT NOT NULL
        ) STRICT;
        CREATE INDEX pdf_block ON pdf_marks(block,number);
        """,
        """
        ALTER TABLE pages ADD COLUMN folder INTEGER NOT NULL DEFAULT 0 CHECK(folder IN (0,1));
        ALTER TABLE blocks ADD COLUMN cell_styles TEXT;
        """,
        """
        ALTER TABLE blocks ADD COLUMN presentation TEXT;
        CREATE TABLE pins(id TEXT PRIMARY KEY, space TEXT NOT NULL REFERENCES worlds(id), name TEXT NOT NULL,
            page TEXT REFERENCES pages(id), block TEXT, search TEXT, due INTEGER, view INTEGER NOT NULL) STRICT;
        CREATE INDEX pins_due ON pins(space,due);
        """,
        """
        ALTER TABLE blocks ADD COLUMN markdown_source TEXT;
        """,
        """
        CREATE TABLE assets_v13(
            hash TEXT PRIMARY KEY CHECK(length(hash)=64),
            data BLOB NOT NULL CHECK(length(data)<=134217728)
        ) STRICT;
        INSERT INTO assets_v13(hash,data) SELECT hash,data FROM assets;
        DROP TABLE assets;
        ALTER TABLE assets_v13 RENAME TO assets;

        CREATE TABLE app_data(
            owner TEXT NOT NULL REFERENCES pages(id) ON DELETE CASCADE,
            app TEXT NOT NULL CHECK(length(trim(app))>0),
            kind TEXT NOT NULL CHECK(length(trim(kind))>0),
            schema_version INTEGER NOT NULL CHECK(schema_version>=1),
            payload TEXT NOT NULL,
            updated TEXT NOT NULL,
            PRIMARY KEY(owner,app,kind)
        ) STRICT;
        CREATE INDEX app_data_app ON app_data(app,kind);

        CREATE TABLE asset_text(
            hash TEXT PRIMARY KEY REFERENCES assets(hash) ON DELETE CASCADE,
            content TEXT NOT NULL
        ) STRICT;

        CREATE VIRTUAL TABLE search_index USING fts5(
            page_id UNINDEXED,
            space UNINDEXED,
            title,
            body,
            metadata,
            asset_content,
            tokenize='unicode61'
        );

        INSERT INTO search_index(page_id,space,title,body,metadata,asset_content)
        SELECT p.id, p.space, p.title,
            COALESCE((SELECT group_concat(b.content, char(10)) FROM blocks b WHERE b.page=p.id AND b.kind<>'results'), ''),
            TRIM(
                COALESCE((SELECT d.kind || ' ' || d.aliases || ' ' || d.categories || ' ' || d.canon FROM details d WHERE d.page=p.id), '') || ' ' ||
                COALESCE((SELECT group_concat(f.name || ' ' || f.value || ' ' || f.source || ' ' || f.perspective || ' ' || f.canon, ' ') FROM facts f WHERE f.owner=p.id), '')
            ),
            ''
        FROM pages p;
        """
    ];

    public static void Apply(SqliteConnection db, string? createName)
    {
        using var probe = db.CreateCommand();
        probe.CommandText = "PRAGMA user_version";
        var preVersion = (long)probe.ExecuteScalar()!;
        bool toggleFk = createName is null && preVersion < Migrations.Length;
        if (toggleFk)
        {
            probe.CommandText = "PRAGMA foreign_keys=OFF";
            probe.ExecuteNonQuery();
        }
        try
        {
            using var transaction = db.BeginTransaction();
            using var cmd = db.CreateCommand();
            cmd.Transaction = transaction;
            long Read(string sql)
            {
                cmd.CommandText = sql;
                return (long)cmd.ExecuteScalar()!;
            }
            var version = Read("PRAGMA user_version");
            if (createName is null && (Read("PRAGMA application_id") != ApplicationId ||
                version < 1 || version > Migrations.Length))
                throw new InvalidDataException("Unsupported Atrament file or schema version.");
            if (createName is not null && Read("SELECT count(*) FROM sqlite_master") != 0)
                throw new InvalidDataException("Expected an empty database.");
            for (var i = version; i < Migrations.Length; i++)
            {
                cmd.CommandText = Migrations[i] + $"\nPRAGMA user_version={i+1};";
                cmd.ExecuteNonQuery();
            }
            if (createName is not null)
            {
                cmd.CommandText = $"PRAGMA application_id={ApplicationId}; INSERT INTO workspace(singleton,id,name) VALUES(1,$id,$name)";
                cmd.Parameters.AddWithValue("$id", Guid.NewGuid().ToString());
                cmd.Parameters.AddWithValue("$name", createName.Trim());
                cmd.ExecuteNonQuery();
            }
            if (Read("SELECT count(*) FROM workspace") != 1 || Read("SELECT count(*) FROM pragma_foreign_key_check") != 0)
                throw new InvalidDataException("Invalid workspace relationships.");
            transaction.Commit();
        }
        finally
        {
            if (toggleFk)
            {
                probe.CommandText = "PRAGMA foreign_keys=ON";
                probe.ExecuteNonQuery();
            }
        }
    }
}
