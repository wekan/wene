// Refresh the offline card layout from the companion WeKan checkout.
const path = require('node:path');
const fs = require('node:fs');
const root = path.resolve(process.argv[2] || '../../..');
const {SECTIONS, sectionFieldsOn} = require(path.join(root,'models/lib/cardSettingsSections'));
const {CARD_SETTINGS_ROWS} = require(path.join(root,'models/lib/cardSettingsRows'));
const {applyCardOrder} = require(path.join(root,'models/lib/cardFieldOrder'));
const en = require(path.join(root,'imports/i18n/data/en.i18n.json'));
const schema = fs.readFileSync(path.join(root,'models/boards.js'),'utf8');
const data = {
  labels:'labelIds', stickers:'stickers', location:'locations',
  receivedDate:'receivedAt', startDate:'startAt', dueDate:'dueAt', endDate:'endAt',
  atRisk:'atRisk', forecast:'forecast', members:'members',assignee:'assignees',
  creator:'userId',requestedBy:'requestedBy',assignedBy:'assignedBy',
  dependencies:'cardDependencies',blocked:'flow.blocked',classOfService:'flow.classOfService',
  moscow:'flow.moscow',wsjf:'flow.wsjf',cardSortingByNumber:'sort',showLists:'listId',
  swimlaneName:'swimlaneId',spentTime:'spentTime',flowtime:'flowStartAt',pomodoro:'pomodoroCount',
  customFields:'customFields',vote:'vote.question',poker:'poker.question',descriptionText:'description',
  scrumSprint:'scrum.sprintId',scrumPastSprints:'scrum.pastSprintIds',scrumRelease:'scrum.releaseIds',
  scrumIssueType:'scrum.issueType',scrumAcceptanceCriteria:'scrum.acceptanceCriteria',
  scrumBacklogRank:'scrum.backlogRank',checklists:'@checklists',subtasks:'@cards',
  attachments:'@attachments',textNotes:'@card_text_notes',comments:'@card_comments'
};
const names={cardSortingByNumber:'sort',showLists:'list',descriptionText:'description',comments:'comments'};
const order=applyCardOrder([]);
console.log('/* Generated with node tools/card_fields.cjs from WeKan card settings. */');
for(const section of SECTIONS) {
  for(const key of sectionFieldsOn('card',order,section.id)){
    if(!data[key]) continue;
    const {card,label}=CARD_SETTINGS_ROWS.find(r=>r.key===key);
    const def = schema.match(new RegExp('^    '+card.field+': [{]([^}]*)[}]','m'))?.[1] || '';
    const enabled = card.scrum ? false : card.default ?? /defaultValue: true/.test(def);
    const flag=card.scrum?'scrum.visibility.'+card.scrum:card.field;
    let anchor=key;
    while(!order.includes(anchor)){
      const after=CARD_SETTINGS_ROWS.find(r=>r.key===anchor)?.card?.after;
      if(!after) break;
      anchor=after;
    }
    const fields=[section.id,en[section.labelKey],key,anchor,flag,en[names[key]||label.at(-1)],data[key],Number(enabled)];
    if(fields.some(v=>v==null)) throw Error(key);
    console.log('{'+fields.map(v=>JSON.stringify(v)).join(',')+'},');
  }
}
