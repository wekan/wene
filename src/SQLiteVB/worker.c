/* Private, offline SQLite worker for CopperSharp. Only read an isolated backup.
 * No disk VFS, shell, loadable extensions or arbitrary SQL input. */
#include "sqlite3.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static int random_bytes(sqlite3_vfs *v, int n, char *out) {
    memset(out, 0, n);
    return n;
}
static int no_time(sqlite3_vfs *v, double *out) { return SQLITE_ERROR; }
static sqlite3_vfs mem = {.iVersion=1, .zName="mem", .mxPathname=128,
    .xRandomness=random_bytes, .xCurrentTime=no_time};
int sqlite3_os_init(void) { return sqlite3_vfs_register(&mem, 1); }
int sqlite3_os_end(void) { return 0; }

typedef struct {
    char title[64], id[48];
    unsigned char list, lane, rank, reserved[13];
} Item;
_Static_assert(sizeof(Item)==128, "VB packet size");
static Item current[37], original[37], edited[37];
static sqlite3 *db;
static char tables[4][128];
static const char *names[] = {"boards", "lists", "swimlanes", "cards"};
static const int first[] = {0,25,31,1}, last[] = {0,30,36,24};

static void fail(const char *msg) {
    fprintf(stderr, "WeNe SQLite: %s (%s)\n", msg, db ? sqlite3_errmsg(db) : "input");
    if (db && !sqlite3_get_autocommit(db)) sqlite3_exec(db,"ROLLBACK",NULL,NULL,NULL);
    exit(20);
}
static int exists(const char *name) {
    FILE *f = fopen(name,"rb");
    if (!f) return 0;
    fclose(f);
    return 1;
}
static void read_map(const char *name, Item *data) {
    FILE *f = fopen(name,"rb");
    if (!f || fread(data,1,sizeof current,f)!=sizeof current || fgetc(f)!=EOF || fclose(f))
        fail(name);
}
static void save(const char *path, const void *buf, size_t n) {
    if (exists(path) || exists("WeNe.tmp")) fail("move previous output first");
    FILE *f = fopen("WeNe.tmp","wb");
    if (!f || fwrite(buf,1,n,f)!=n || fclose(f) || rename("WeNe.tmp",path)) fail(path);
}
static void open_copy(void) {
    if (exists("wekan.sqlite-wal") || exists("wekan.sqlite-shm") || exists("wekan.sqlite-journal"))
        fail("use an offline DELETE-mode backup");
    FILE *f = fopen("wekan.sqlite","rb");
    if (!f || fseek(f,0,SEEK_END)) fail("wekan.sqlite");
    long n=ftell(f);
    if (n<512 || n>64L*1024*1024 || fseek(f,0,SEEK_SET)) fail("snapshot size");
    unsigned char *p=sqlite3_malloc(n);
    if (!p || fread(p,1,n,f)!=(size_t)n || fclose(f) || p[18]!=1 || p[19]!=1)
        fail("need memory and a DELETE-mode snapshot");
    if (sqlite3_open(":memory:",&db) || sqlite3_deserialize(db,"main",p,n,n,
        SQLITE_DESERIALIZE_FREEONCLOSE | SQLITE_DESERIALIZE_RESIZEABLE)) fail("deserialize");
    sqlite3_db_config(db,SQLITE_DBCONFIG_DEFENSIVE,1,NULL);
    sqlite3_db_config(db,SQLITE_DBCONFIG_TRUSTED_SCHEMA,0,NULL);
    sqlite3_db_config(db,SQLITE_DBCONFIG_ENABLE_TRIGGER,0,NULL);
}
static sqlite3_stmt *prepare(const char *sql) {
    sqlite3_stmt *s;
    if (sqlite3_prepare_v2(db,sql,-1,&s,NULL)) fail("prepare");
    return s;
}
static void bind(sqlite3_stmt *s,int i,const char *v) {
    if (sqlite3_bind_text(s,i,v,-1,SQLITE_STATIC)) fail("bind");
}
static const char *text(sqlite3_stmt *s,int col,size_t size) {
    if (sqlite3_column_type(s,col)!=SQLITE_TEXT) fail("expected string");
    const char *p=(const char *)sqlite3_column_text(s,col);
    if (!p || !*p || strlen(p)>=size || strlen(p)!=(size_t)sqlite3_column_bytes(s,col))
        fail("empty or oversized field");
    return p;
}
static int lookup(int group,const char *id) {
    for (int i=first[group];i<=last[group];i++) if (!strcmp(current[i].id,id)) return i;
    fail("unresolved list or lane");
    return 0;
}
#define DOC "_ferretdb_sjson"
#define FIELD(x) "json_extract(" DOC ",'$." x "')"
#define TYPE(x) FIELD("$s.p." x ".t")
static void collect(int group) {
    sqlite3_stmt *s=prepare("SELECT table_name FROM _ferretdb_collections WHERE name=?");
    bind(s,1,names[group]);
    if (sqlite3_step(s)!=SQLITE_ROW) fail(names[group]);
    strcpy(tables[group],text(s,0,sizeof tables[0]));
    sqlite3_finalize(s);
    char sql[1400];
    sqlite3_snprintf(sizeof sql,sql,
        "SELECT " FIELD("_id") "," FIELD("title") "," TYPE("_id") "," TYPE("title")
        "," FIELD("listId") "," FIELD("swimlaneId") "," TYPE("listId") "," TYPE("swimlaneId")
        "," TYPE("sort") "," TYPE("boardId") "," FIELD("$s.p.sort.bits") " FROM \"%w\" WHERE %s=? AND NOT coalesce("
        FIELD("archived") ",0) ORDER BY " FIELD("sort") "," FIELD("_id"),
        tables[group],group ? FIELD("boardId") : FIELD("_id"));
    s=prepare(sql);
    bind(s,1,current[0].id);
    int rc, i=first[group];
    while ((rc=sqlite3_step(s))==SQLITE_ROW) {
        if (i>last[group]) fail("board exceeds DAT limits");
        Item *r=&current[i];
        if (strcmp(text(s,2,16),"string") || (group && (strcmp(text(s,3,16),"string") ||
            strcmp(text(s,9,16),"string")))) fail("SJSON string type");
        if (group) {
            strcpy(r->id,text(s,0,sizeof r->id));
            strcpy(r->title,text(s,1,sizeof r->title));
        }
        if (group==3) {
            if (sqlite3_column_type(s,10)!=SQLITE_NULL || strcmp(text(s,6,16),"string") || strcmp(text(s,7,16),"string") ||
                (strcmp(text(s,8,16),"double") && strcmp(text(s,8,16),"int") &&
                 strcmp(text(s,8,16),"long"))) fail("SJSON card type");
            r->list=lookup(1,text(s,4,48));
            r->lane=lookup(2,text(s,5,48));
            for (int j=1;j<i;j++)
                if (current[j].list==r->list && current[j].lane==r->lane) r->rank++;
        }
        i++;
    }
    if (rc!=SQLITE_DONE || (group!=3 && i==first[group])) fail(names[group]);
    sqlite3_finalize(s);
}
static void exec_sql(const char *sql) {
    if (sqlite3_exec(db,sql,NULL,NULL,NULL)) fail(sql);
}
static void apply(void) {
    read_map("Board.map",original);
    read_map("Board.edit",edited);
    if (memcmp(original,current,sizeof current) || memcmp(original,edited,sizeof(Item)))
        fail("source changed");
    unsigned char moved[6][6]={0};
    unsigned char used[6][6][24]={0};
    for (int i=1;i<=36;i++) {
        Item *a=&original[i], *b=&edited[i];
        if (memcmp(a->id,b->id,48) || !memchr(b->title,0,64) ||
            (!!a->title[0] != !!b->title[0])) fail("invalid edit");
        if (i>24 || !a->id[0]) continue;
        if (b->list<25 || b->list>30 || b->lane<31 || b->lane>36 || b->rank>=24 ||
            !current[b->list].id[0] || !current[b->lane].id[0] ||
            used[b->list-25][b->lane-31][b->rank]++) fail("invalid location");
        if (a->list!=b->list || a->lane!=b->lane || a->rank!=b->rank) {
            moved[a->list-25][a->lane-31]=1;
            moved[b->list-25][b->lane-31]=1;
        }
    }
    /* Refuse stores whose derived state depends on triggers this tool cannot run. */
    sqlite3_stmt *check=prepare("SELECT 1 FROM sqlite_schema WHERE type='trigger' LIMIT 1");
    if (sqlite3_step(check)!=SQLITE_DONE) fail("triggers require the originating application");
    sqlite3_finalize(check);
    exec_sql("BEGIN");
    for (int i=1;i<=36;i++) {
        Item *b=&edited[i];
        if (!b->id[0]) continue;
        int move=i<=24 && moved[b->list-25][b->lane-31];
        if (!move && !strcmp(b->title,original[i].title)) continue;
        char sql[900];
        const char *args=move ? ",'$.listId',?3,'$.swimlaneId',?4,'$.sort',?5" : "";
        sqlite3_snprintf(sizeof sql,sql,"UPDATE \"%w\" SET " DOC "=CASE typeof(" DOC ") "
            "WHEN 'blob' THEN jsonb_set(" DOC ",'$.title',?1%s) ELSE json_set(" DOC
            ",'$.title',?1%s) END WHERE " FIELD("_id") "=?2 AND " FIELD("boardId") "=?6",
            tables[i<=24?3:i<=30?1:2],args,args);
        sqlite3_stmt *s=prepare(sql);
        bind(s,1,b->title); bind(s,2,b->id); bind(s,6,current[0].id);
        if (move) {
            bind(s,3,current[b->list].id); bind(s,4,current[b->lane].id);
            if (sqlite3_bind_int(s,5,b->rank)) fail("rank");
        }
        if (sqlite3_step(s)!=SQLITE_DONE || sqlite3_changes(db)!=1) fail("update");
        sqlite3_finalize(s);
    }
    exec_sql("COMMIT");
    sqlite3_int64 n=0;
    unsigned char *data=sqlite3_serialize(db,"main",&n,SQLITE_SERIALIZE_NOCOPY);
    if (!data || n<=0 || n>0x7fffffff) fail("serialize");
    save("Edited.sqlite",data,(size_t)n);
}
int main(int argc,char **argv) {
    if (argc!=2 || (strcmp(argv[1],"read") && strcmp(argv[1],"write"))) {
        puts("WeSQLite is a helper. Start ReadVB.hunk in a fresh directory,\n"
             "then run KanbanVB.hunk and WriteVB.hunk.");
        return 20;
    }
    FILE *f=fopen("Board.id","rb");
    char id[52];
    if (!f || !fgets(id,sizeof id,f) || fgetc(f)!=EOF || fclose(f)) fail("Board.id");
    id[strcspn(id,"\r\n")]=0;
    if (!*id || strlen(id)>=48) fail("board ID");
    strcpy(current[0].id,id);
    open_copy();
    for (int i=0;i<4;i++) collect(i);
    if (!strcmp(argv[1],"read")) save("Board.map",current,sizeof current);
    else apply();
    sqlite3_close(db);
    return 0;
}
