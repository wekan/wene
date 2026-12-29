"""Add viewport indexes to a private, offline WeNe copy of a FerretDB file."""
import sqlite3
import sys
from pathlib import Path

def prepare(db):
    active = "NOT coalesce(json_extract(_ferretdb_sjson,'$.archived'),0)"
    def fields(*keys):
        return ','.join(f"json_extract(_ferretdb_sjson,'$.{key}')" for key in keys)
    for name in ('boards','lists','swimlanes','cards'):
        row=db.execute('SELECT table_name FROM _ferretdb_collections WHERE name=?',(name,)).fetchone()
        if not row:
            raise ValueError(f'Missing {name}')
        table=row[0].replace('"','""')
        db.execute(f'CREATE INDEX IF NOT EXISTS wene_{name}_id ON "{table}" ({fields("_id")}) WHERE {active}')
        if name!='boards':
            keys=['boardId']
            if name=='cards':
                keys.extend(['swimlaneId','listId'])
                db.execute(f'CREATE INDEX IF NOT EXISTS wene_subtasks ON "{table}" ({fields("parentId","subtaskSort")}) WHERE {active}')
            # Match the worker's LIVE predicate so counts stay index-only even
            # when the snapshot has large descriptions. Use a new name so
            # running prepare again also upgrades previously indexed copies.
            live = active + " AND json_extract(_ferretdb_sjson,'$.deletedAt') IS NULL"
            db.execute(f'CREATE INDEX IF NOT EXISTS wene_{name}_live ON "{table}" '
                       f'({fields(*keys,"sort","_id")}) WHERE {live}')

    # Optional collections are queried only when their section is displayed.
    for name, keys in {
        'users': ('_id',), 'customFields': ('_id',),
        'checklists': ('cardId','sort','_id'),
        'checklistItems': ('checklistId','sort','_id'),
        'card_comments': ('cardId','createdAt'),
        'card_text_notes': ('cardId','createdAt'),
        'activities': ('cardId','createdAt'),
        'attachments': ('cardId','meta.cardId'),
    }.items():
        row=db.execute('SELECT table_name FROM _ferretdb_collections WHERE name=?',(name,)).fetchone()
        if row:
            table=row[0].replace('"','""')
            expr=fields(*keys)
            if name=='attachments':
                expr=f'coalesce({expr})'
            db.execute(f'CREATE INDEX IF NOT EXISTS wene_{name}_detail ON "{table}" ({expr})')

if __name__=='__main__':
    with sqlite3.connect(Path(sys.argv[1]).resolve().as_uri()+'?mode=rw',uri=True) as db:
        db.execute('BEGIN EXCLUSIVE')
        prepare(db)
