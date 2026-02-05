using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using ThatDaleDudesLibrary;
using Yukar.Engine;
using Yukar.Common.GameData;
using Yukar.Common.Resource;
using Yukar.Common.Rom;
using static Yukar.Common.Rom.LayoutProperties;
using static Yukar.Common.Rom.MenuSettings;

// @@link ThatDaleDudesLibrary.NET.dll

namespace Bakin
{
    // ============================================
    // Quest System V1.5.1
    // By ThatDaleDude
    // https://thatdaledude.itch.io/quest-system
    // Copyright © 2025
    // ============================================
    
    public class QuestSystem : BakinObject
    {
        #region General Data
        
        private readonly HelperClass _helper = new HelperClass();
        private readonly StopWatch _stopWatch = new StopWatch();
        private bool _saveLock;

        private const string ShowQuestsMenuSwitch = "ShowQuestsMenu";

        private const int MaxQuestsPerPage = 13;
        private int _currentQuestListPageNum = 1;
        private int _maxQuestPages;
        private int _selectedQuestIndex;

        private const int MaxObjectivesPerPage = 9;
        private int _currentObjectiveListPageNum = 1;
        private int _maxObjectivePages;

        private IList<SoundResource> _availableSounds;
        private string _decideSeName;
        private string _cancelSeName;
        private string _cursorSeName;
        
        private SettingsChunk _settings;
        private IList<QuestChunk> _quests;
        private QuestChunk _currentQuest;
        private SystemData _system;
        private Party _party;
        
        private enum HudState
        {
            None,
            FilterSelect,
            QuestList,
            StartBanner,
            CompleteBanner,
            ObjectiveDetails
        }
        
        private HudState _currentState;
        private bool _layoutReady;
        private LayoutDrawer _layoutDrawer;
        private IEnumerable<LayoutNode> _allLayoutNodes;
        private bool _missingLayoutNodes;
        private readonly IList<string> _missingResources = new List<string>();
        
        #endregion
        
        #region Quest List Layout Data
        
        private LayoutNode _questList;
        private MenuItem _questListContainer;
        private MenuItem _questTitle;
        private MenuItem _questDescriptionContainer;
        private MenuItem _questDescription;
        private MenuItem _questGiverLabel;
        private MenuItem _questGiver;
        private MenuItem _questObjective1;
        private MenuItem _questObjective1Status;
        private MenuItem _questObjective2;
        private MenuItem _questObjective2Status;
        private MenuItem _questObjective3;
        private MenuItem _questObjective3Status;
        private MenuItem _questObjective4;
        private MenuItem _questObjective4Status;
        private MenuItem _viewObjectiveDetails;
        private MenuItem _plusAdditionalObjectives;
        private MenuItem _questReward1;
        private MenuItem _questReward2;
        private MenuItem _questReward3;
        private MenuItem _questReward4;
        private MenuItem _questReward5;
        private MenuItem _questReward6;
        private MenuItem _pageLabel;
        private MenuItem _pageSeparator;
        private MenuItem _currentPageNumMenuItem;
        private MenuItem _maxPageNumMenuItem;
        
        
        #endregion
        
        #region Quest Filter Layout Data
        
        private LayoutNode _questTypeSelection;
        private MenuItem _questTypeFilterOptions;
        private int _filterIndex;
        private string _selectedFilter;
        private readonly List<string> _filterOptions = new List<string> { "Active", "Main", "Side", "Completed" };
        
        #endregion
        
        #region Quest Banner Layout Data
        
        private LayoutNode _questBanner;
        private MenuItem _bannerTitle;
        
        #endregion
        
        #region Objective Details Layout Data

        private LayoutNode _objectiveDetails;
        private MenuItem _objectivesListContainer;
        private MenuItem _objectivesQuestTitle;
        private MenuItem _objectiveDescription;
        private MenuItem _objectiveStatus;
        private MenuItem _objectiveProgressRef1;
        private MenuItem _objectiveProgress1;
        private MenuItem _objectiveProgressRef2;
        private MenuItem _objectiveProgress2;
        private MenuItem _objectiveProgressRef3;
        private MenuItem _objectiveProgress3;
        private MenuItem _objectiveProgressRef4;
        private MenuItem _objectiveProgress4;
        private MenuItem _objectivePageLabel;
        private MenuItem _objectivePageSeparator;
        private MenuItem _objectiveCurrentPageNum;
        private MenuItem _objectiveMaxPageNum;
        
        #endregion

        # region Quest Banner Cache Buster

        private bool _isTestPlay;
        private bool _cacheBusted;

        #endregion

        #region ChunkIds

        private readonly Guid _questChunkId = new Guid("C4A0B6BA-8C8E-4640-AC76-B2A018B518D4");
        private readonly Guid _settingsChunkId = new Guid("D578A988-5D69-4D56-B855-E5505481CCEB");
        private readonly Guid _saveDataChunkId = new Guid("57E8C080-1C70-425D-A146-6152E7354928");

        #endregion

        public override void Start()
        {
            _isTestPlay = GameMain.instance?.IsTestPlayMode ?? false;
            
            InitialiseChunkData();

            _availableSounds = catalog.getFullList().OfType<SoundResource>().ToList();
            _cancelSeName = _availableSounds.FirstOrDefault(x => x.guId == catalog.getGameSettings().seCancel)?.Name;
            _decideSeName = _availableSounds.FirstOrDefault(x => x.guId == catalog.getGameSettings().seDecide)?.Name;
            _cursorSeName = _availableSounds.FirstOrDefault(x => x.guId == catalog.getGameSettings().seSelect)?.Name;

            _allLayoutNodes = catalog.getLayoutProperties().UserLayoutNodes;
            _questTypeSelection = _allLayoutNodes.FirstOrDefault(x => x.SearchTag == "QuestTypeSelection");
            _questTypeFilterOptions = _questTypeSelection?.MenuSettings.items.FirstOrDefault(x => x.SearchTag == "$QuestTypeFilter");
            _questBanner = _allLayoutNodes.FirstOrDefault(x => x.SearchTag == "QuestBanner");

            GetQuestListNodeData();
            GetQuestBannerNodeData();
            GetObjectiveDetailsNodeData();
            SetupQuestFilterSelection();
            
            _missingLayoutNodes = MissingRequiredData();
        }

        public override void Update()
        {
            if (_missingLayoutNodes)
            {
                ShowMissingResourceWarningIfRequired();
                return;
            }

            InitialiseSystem();

            if (_helper.GameHasBeenSaved(catalog, mapScene))
            {
                if (!_saveLock)
                {
                    _saveLock = true;
                    HandleGameSave();
                }
            }
            else
            {
                _saveLock = false;
            }
            
            UpdateQuestStatuses();
            UpdateQuestObjectiveStatus();
            BannerDurationChecks();
            
            if (!_system.GetSwitch(ShowQuestsMenuSwitch))
            {
                return;
            }

            if (_layoutDrawer == null)
            {
                mapScene.LockControl();
                _currentState = HudState.FilterSelect;
                
                SetupLayout(_questTypeSelection);
            }
            
            switch (_currentState)
            {
                case HudState.FilterSelect:
                    QuestFilterChecks();
                    break;
                case HudState.QuestList:
                    QuestListChecks();
                    break;
                case HudState.ObjectiveDetails:
                    ObjectivesListChecks();
                    break;
                case HudState.None:
                    return;
                default:
                    throw new ArgumentOutOfRangeException($"Quest System Plugin: {_currentState} is not a valid state");
            }
        }

        public override void AfterDraw()
        {
            if (_layoutDrawer == null)
            {
                return;
            }

            _layoutDrawer.Update();
            _layoutDrawer.Draw();
        }

        private void UpdateQuestStatuses()
        {
            // Check for quests that should now be active
            foreach (var quest in _quests.Where(x => !x.Active && !x.Complete))
            {
                if (!ConditionsMet(quest.StartConditions))
                {
                    continue;
                }
                
                quest.Active = true;
                    
                if (quest.StartBannerShown || !_settings.BannerSettings.QuestStartBannerEnabled || !quest.ShowStartBanner)
                {
                    continue;
                }

                quest.StartBannerShown = true;
                ShowBanner(quest.Title, false);
            }
            
            // Check for quests that should now be complete
            foreach (var quest in _quests.Where(x => x.Active && !x.Complete))
            {
                if (!quest.Objectives.All(x => x.Complete))
                {
                    continue;
                }

                if (!quest.Repeatable)
                {
                    quest.Complete = true;
                }
                
                if (quest.Rewards.Any())
                {
                    GiveQuestRewards(quest.Rewards);
                }

                if (quest.Objectives.SelectMany(x => x.CompletionConditions).Any(x => x.AutoRemoveItems))
                {
                    var conditionsWithItemRemoval = quest.Objectives
                        .SelectMany(x => x.CompletionConditions)
                        .Where(x => x.Type == ConditionType.Item && x.AutoRemoveItems);
                    
                    foreach (var condition in conditionsWithItemRemoval)
                    {
                        RemoveItems(condition);
                    }
                }
                
                if (!_settings.BannerSettings.QuestCompleteBannerEnabled || !quest.ShowCompletedBanner)
                {
                    continue;
                }

                quest.CompleteBannerShown = true;
                ShowBanner(quest.Title, true);

                if (quest.Repeatable)
                {
                    ResetQuest(quest);
                }
            }
        }

        private void ResetQuest(QuestChunk quest)
        {
            quest.CompleteBannerShown = false;

            foreach (var objective in quest.Objectives)
            {
                objective.Complete = false;

                foreach (var condition in objective.CompletionConditions.Where(x => x.Type == ConditionType.Switch || x.Type == ConditionType.Variable))
                {
                    switch (condition.Type)
                    {
                        case ConditionType.Switch:
                            var currentValue = _system.GetSwitch(condition.SwitchName);
                            _system.SetSwitch(condition.SwitchName, !currentValue);
                            break;
                        
                        case ConditionType.Variable:
                            _system.SetVariable(condition.VariableName, 0);
                            break;
                        
                        default:
                            continue;
                    }
                }
            }
        }

        private void GiveQuestRewards(IEnumerable<RewardChunk> rewards)
        {
            foreach (var reward in rewards)
            {
                switch (reward.Type)
                {
                    case RewardType.Gold:
                        _party.AddMoney(reward.Gold);
                        break;
                    
                    case RewardType.CustomCurrency:
                        var currentCurrency = _system.GetVariable(_settings.CustomCurrency.VariableName);
                        _system.SetVariable(_settings.CustomCurrency.VariableName, currentCurrency + reward.CustomCurrency);
                        break;
                    
                    case RewardType.Item:
                        var item = catalog.getItemFromName<NItem>(reward.ItemName);
                        if (item == null) break;
                        _party.AddItem(item.guId, reward.ItemQuantity);
                        break;
                    
                    case RewardType.Equipment:
                        var equipment = catalog.getItemFromName<NItem>(reward.EquipmentName);
                        if (equipment == null) break;
                        _party.AddItem(equipment.guId, reward.EquipmentQuantity);
                        break;
                    
                    case RewardType.Experience:
                        foreach (var player in _party.Players)
                        {
                            player.AddExp(reward.Experience, catalog);
                        }
                        break;
                    
                    case RewardType.Variable:
                        var currentValue = _system.GetVariable(reward.VariableName);
                        _system.SetVariable(reward.VariableName, currentValue + (double)reward.VariableValue);
                        break;
                }
            }
        }

        private void RemoveItems(ConditionChunk condition)
        {
            var item = catalog.getItemFromName<NItem>(condition.ItemName);

            if (item == null)
            {
                _helper.PushLog($"Couldn't find item {condition.ItemName} when trying to remove following quest completion", "QUEST SYSTEM");
                return;
            }
            
            var currentNum = _party.GetItemStack(item.guId).num;
            var remainingAmount = currentNum - condition.ItemQuantity;

            if (remainingAmount <= 0)
            {
                _party.RemoveItem(_party.GetItemStack(item.guId));
                return;
            }

            _party.GetItemStack(item.guId).num = remainingAmount;
        }

        private void UpdateQuestObjectiveStatus()
        {
            foreach (var quest in _quests.Where(x => x.Active && !x.Complete))
            {
                // Check for objectives that should now be active
                foreach (var objective in quest.Objectives.Where(x => !x.Complete))
                {
                    objective.Active = ConditionsMet(objective.StartConditions);
                }

                var test = quest.Objectives.Where(x => x.Active && x.Complete).ToList();

                foreach (var objective in test)
                {
                    _helper.PushLog($"Objective in progress: {objective.ReferenceName}");

                    foreach (var condition in objective.CompletionConditions)
                    {
                        _helper.PushLog($"Condition type: {condition.Type}");
                        _helper.PushLog($"Condition switch name: {condition.SwitchName}");

                        if (condition.Type == ConditionType.Switch)
                        {
                            _helper.PushLog($"Switch status: {_system.GetSwitch(condition.SwitchName)}");
                        }
                    }
                    
                    _helper.PushLog($"Completion conditions met? {ConditionsMet(objective.CompletionConditions)}");
                }
                
                // Check for objectives that should now be complete
                foreach (var objective in quest.Objectives.Where(x => x.Active && !x.Complete))
                {
                    objective.Complete = ConditionsMet(objective.CompletionConditions);
                }
            }
        }

        private void BannerDurationChecks()
        {
            if (_currentState == HudState.StartBanner && _layoutDrawer != null)
            {
                if (_stopWatch.ElapsedSecond >= _settings.BannerSettings.QuestStartBannerDuration || _helper.CancelButtonPressed())
                {
                    ReleaseLayout();
                    _stopWatch.Stop();
                }
            }

            if (_currentState == HudState.CompleteBanner && _layoutDrawer != null)
            {
                if (_stopWatch.ElapsedSecond >= _settings.BannerSettings.QuestCompleteBannerDuration || _helper.CancelButtonPressed())
                {
                    _currentState = HudState.FilterSelect;
                    ReleaseLayout();
                    _stopWatch.Stop();
                }
            }
        }

        private void ShowBanner(string questTitle, bool completed)
        {
            if (_layoutDrawer != null)
            {
                return;
            }

            _bannerTitle.text = completed
                ? GetBannerCompleteText(questTitle)
                : GetBannerStartText(questTitle);

            _bannerTitle.PropertyChanged?.Invoke();

            _currentState = completed ? HudState.CompleteBanner : HudState.StartBanner;
            _layoutDrawer = new LayoutDrawer(GameMain.instance, catalog, _questBanner);
            _layoutDrawer.Show();

            if ((!completed && _settings.BannerSettings.QuestStartBannerPlayAudio) 
                || (completed && _settings.BannerSettings.QuestCompleteBannerPlayAudio))
            {
                var audioName = completed
                    ? _settings.BannerSettings.QuestCompleteAudioName
                    : _settings.BannerSettings.QuestStartAudioName;
                
                var volume = completed
                    ? _settings.BannerSettings.QuestCompleteBannerAudioVolume
                    : _settings.BannerSettings.QuestStartBannerAudioVolume;
                
                var tempo = completed
                    ? _settings.BannerSettings.QuestCompleteBannerAudioTempoPitch
                    : _settings.BannerSettings.QuestStartBannerAudioTempoPitch;
                
                _helper.PlaySound(catalog, audioName, volume, tempo, _availableSounds);
            }

            _stopWatch.Reset();
            _stopWatch.Start();
        }

        private string GetBannerStartText(string questTitle)
        {
            if (!_settings.BannerSettings.CustomiseStartBannerTitle)
            {
                return $"{questTitle} Started";
            }

            return _settings.BannerSettings.IncludeQuestTitleStartBannerTitle
                ? $"{questTitle} {_settings.BannerSettings.QuestStartBannerTitle}"
                : _settings.BannerSettings.QuestStartBannerTitle;
        }

        private string GetBannerCompleteText(string questTitle)
        {
            if (!_settings.BannerSettings.CustomiseCompleteBannerTitle)
            {
                return $"{questTitle} Completed";
            }

            return _settings.BannerSettings.IncludeQuestTitleCompleteBannerTitle
                ? $"{questTitle} {_settings.BannerSettings.QuestCompleteBannerTitle}"
                : _settings.BannerSettings.QuestCompleteBannerTitle;
        }

        private bool ConditionsMet(IEnumerable<ConditionChunk> conditions)
        {
            foreach (var condition in conditions)
            {
                switch (condition.Type)
                {
                    case ConditionType.Switch:
                        if (!_system.GetSwitch(condition.SwitchName))
                        {
                            return false;
                        }
                        
                        break;
                    
                    case ConditionType.Variable:
                        if (!VariableConditionMet(condition))
                        {
                            return false;
                        }

                        break;
                    
                    case ConditionType.Item:
                        if (_party.Items.All(x => x.item.Name != condition.ItemName)
                            || _party.Items.First(x => x.item.Name == condition.ItemName).num < condition.ItemQuantity)
                        {
                            return false;
                        }

                        break;
                    
                    case ConditionType.Level:
                        if (_party.Players.All(x => x.level < condition.Level))
                        {
                            return false;
                        }

                        break;
                    
                    default:
                        return false;
                }
            }

            return true;
        }

        private bool VariableConditionMet(ConditionChunk condition)
        {
            var currentVariableValue = _system.GetVariable(condition.VariableName);

            switch (condition.VariableComparisonType)
            {
                case ComparisonType.EqualTo:
                    if (currentVariableValue == (double)condition.VariableValue)
                    {
                        break;
                    }

                    return false;
                
                case ComparisonType.NotEqualTo:
                    if (currentVariableValue != (double)condition.VariableValue)
                    {
                        break;
                    }

                    return false;
                
                case ComparisonType.GreaterThan:
                    if (currentVariableValue > (double)condition.VariableValue)
                    {
                        break;
                    }

                    return false;
                
                case ComparisonType.GreaterThanOrEqual:
                    if (currentVariableValue >= (double)condition.VariableValue)
                    {
                        break;
                    }

                    return false;
                
                case ComparisonType.LessThan:
                    if (currentVariableValue < (double)condition.VariableValue)
                    {
                        break;
                    }

                    return false;
                
                case ComparisonType.LessThanOrEqual:
                    if (currentVariableValue <= (double)condition.VariableValue)
                    {
                        break;
                    }

                    return false;
                
                default:
                    return false;
            }

            return true;
        }

        private void GetQuestListNodeData()
        {
            _questList = _allLayoutNodes.FirstOrDefault(x => x.SearchTag == "QuestList");

            if (_questList == null)
            {
                return;
            }

            var questListMenuItems = _questList.MenuSettings.items;
            _questListContainer = questListMenuItems.FirstOrDefault(x => x.SearchTag == "$QuestListContainer");
            var questDetailsContainer = questListMenuItems.FirstOrDefault(x => x.SearchTag == "$detailsWindow")?.subItems;
            var questObjectives = questDetailsContainer?.FirstOrDefault(x => x.SearchTag == "$questObjectivesContainer")?.subItems;
            var questRewards = questDetailsContainer?.FirstOrDefault(x => x.SearchTag == "$questRewardsContainer")?.subItems;

            if (_questListContainer == null
                || questDetailsContainer == null
                || questObjectives == null 
                || questRewards == null)
            {
                return;
            }

            _questListContainer.subItems.Clear();

            _questTitle = questDetailsContainer.FirstOrDefault(x => x.SearchTag == "$infoTitle");
            _questDescriptionContainer = questDetailsContainer.FirstOrDefault(x => x.SearchTag == "$questDescriptionContainer");
            _questDescription = _questDescriptionContainer?.subItems.FirstOrDefault(x => x.SearchTag == "$infoDescription");

            _questGiverLabel = questDetailsContainer.FirstOrDefault(x => x.SearchTag == "$questGiverContainer")?.subItems
                .FirstOrDefault(x => x.SearchTag == "$infoGiverLabel");
            _questGiver = questDetailsContainer.FirstOrDefault(x => x.SearchTag == "$questGiverContainer")?.subItems
                .FirstOrDefault(x => x.SearchTag == "$infoGiver");

            _questObjective1 = questObjectives.FirstOrDefault(x => x.SearchTag == "$infoObjective1");
            _questObjective1Status = questObjectives.FirstOrDefault(x => x.SearchTag == "$infoObjective1Status");
            _questObjective2 = questObjectives.FirstOrDefault(x => x.SearchTag == "$infoObjective2");
            _questObjective2Status = questObjectives.FirstOrDefault(x => x.SearchTag == "$infoObjective2Status");
            _questObjective3 = questObjectives.FirstOrDefault(x => x.SearchTag == "$infoObjective3");
            _questObjective3Status = questObjectives.FirstOrDefault(x => x.SearchTag == "$infoObjective3Status");
            _questObjective4 = questObjectives.FirstOrDefault(x => x.SearchTag == "$infoObjective4");
            _questObjective4Status = questObjectives.FirstOrDefault(x => x.SearchTag == "$infoObjective4Status");
            _viewObjectiveDetails = questObjectives.FirstOrDefault(x => x.SearchTag == "$infoShowAllObjectives");
            _plusAdditionalObjectives = questObjectives.FirstOrDefault(x => x.SearchTag == "$plusAdditionalObjectives");

            _questReward1 = questRewards.FirstOrDefault(x => x.SearchTag == "$infoReward1");
            _questReward2 = questRewards.FirstOrDefault(x => x.SearchTag == "$infoReward2");
            _questReward3 = questRewards.FirstOrDefault(x => x.SearchTag == "$infoReward3");
            _questReward4 = questRewards.FirstOrDefault(x => x.SearchTag == "$infoReward4");
            _questReward5 = questRewards.FirstOrDefault(x => x.SearchTag == "$infoReward5");
            _questReward6 = questRewards.FirstOrDefault(x => x.SearchTag == "$infoReward6");

            _pageLabel = questListMenuItems.FirstOrDefault(x => x.SearchTag == "$infoPageLabel");
            _pageSeparator = questListMenuItems.FirstOrDefault(x => x.SearchTag == "$infoPageSeparator");
            _currentPageNumMenuItem = questListMenuItems.FirstOrDefault(x => x.SearchTag == "$infoCurrentPageNum");
            _maxPageNumMenuItem = questListMenuItems.FirstOrDefault(x => x.SearchTag == "$infoMaxPageNum");
        }

        private void GetQuestBannerNodeData()
        {
            _questBanner = _allLayoutNodes.FirstOrDefault(x => x.SearchTag == "QuestBanner");

            if (_questBanner == null)
            {
                return;
            }

            _bannerTitle = _questBanner.MenuSettings.items.FirstOrDefault(x => x.SearchTag == "BannerWindow")
                ?.subItems.FirstOrDefault(x => x.SearchTag == "$infoBannerTitle");
        }

        private void GetObjectiveDetailsNodeData()
        {
            _objectiveDetails = _allLayoutNodes.FirstOrDefault(x => x.SearchTag == "QuestObjectivesList");

            if (_objectiveDetails == null)
            {
                return;
            }

            var objectivesListMenuItems = _objectiveDetails.MenuSettings.items;
            _objectivesListContainer = objectivesListMenuItems.FirstOrDefault(x => x.SearchTag == "$ObjectiveListContainer");
            var objectiveDetailsContainer = objectivesListMenuItems.FirstOrDefault(x => x.SearchTag == "$objectiveDetailsWindow")?.subItems;
            _objectivesQuestTitle = objectiveDetailsContainer?.FirstOrDefault(x => x.SearchTag == "$infoObjectiveTitle");
            _objectiveDescription = objectiveDetailsContainer?.FirstOrDefault(x => x.SearchTag == "$objectiveDescriptionContainer")
                ?.subItems.FirstOrDefault(x => x.SearchTag == "$infoObjectiveDescription");

            _objectiveStatus = objectiveDetailsContainer?.FirstOrDefault(x => x.SearchTag == "$objectiveStatusContainer")
                ?.subItems.FirstOrDefault(x => x.SearchTag == "$infoObjectiveStatus");

            var objectiveProgressContainer = objectiveDetailsContainer?.FirstOrDefault(x => x.SearchTag == "$objectiveProgressContainer");
            _objectiveProgressRef1 = objectiveProgressContainer?.subItems.FirstOrDefault(x => x.SearchTag == "$objectiveProgressRef1");
            _objectiveProgress1 = objectiveProgressContainer?.subItems.FirstOrDefault(x => x.SearchTag == "$objectiveProgress1");
            _objectiveProgressRef2 = objectiveProgressContainer?.subItems.FirstOrDefault(x => x.SearchTag == "$objectiveProgressRef2");
            _objectiveProgress2 = objectiveProgressContainer?.subItems.FirstOrDefault(x => x.SearchTag == "$objectiveProgress2");
            _objectiveProgressRef3 = objectiveProgressContainer?.subItems.FirstOrDefault(x => x.SearchTag == "$objectiveProgressRef3");
            _objectiveProgress3 = objectiveProgressContainer?.subItems.FirstOrDefault(x => x.SearchTag == "$objectiveProgress3");
            _objectiveProgressRef4 = objectiveProgressContainer?.subItems.FirstOrDefault(x => x.SearchTag == "$objectiveProgressRef4");
            _objectiveProgress4 = objectiveProgressContainer?.subItems.FirstOrDefault(x => x.SearchTag == "$objectiveProgress4");

            _objectivePageLabel = objectivesListMenuItems.FirstOrDefault(x => x.SearchTag == "$infoObjectivePageLabel");
            _objectivePageSeparator = objectivesListMenuItems.FirstOrDefault(x => x.SearchTag == "$infoObjectivePageSeparator");
            _objectiveCurrentPageNum = objectivesListMenuItems.FirstOrDefault(x => x.SearchTag == "$infoObjectiveCurrentPageNum");
            _objectiveMaxPageNum = objectivesListMenuItems.FirstOrDefault(x => x.SearchTag == "$infoObjectiveMaxPageNum");
        }

        private void QuestFilterChecks()
        {
            if (_helper.CancelButtonPressed())
            {
                _helper.PlaySound(catalog, _cancelSeName, availableSounds: _availableSounds);
                ReleaseLayout();
                _system.SetSwitch(ShowQuestsMenuSwitch, false);
                mapScene.UnlockControl();
                return;
            }

            if (_helper.ActionButtonPressed())
            {
                _helper.PlaySound(catalog, _decideSeName, availableSounds: _availableSounds);
                _currentState = HudState.QuestList;
                _filterIndex = _layoutDrawer.GetSelectIndex();
                _selectedFilter = _layoutDrawer.GetSelectMenuItem().name;

                _maxQuestPages = (int)Math.Ceiling((double)_quests.Count / MaxQuestsPerPage);

                ShowQuestsList();
            }
        }

        private void QuestListChecks()
        {
            SetQuestDetails();
            
            if (_helper.ActionButtonPressed() && _layoutReady && !string.IsNullOrWhiteSpace(_questTitle.text))
            {
                _selectedQuestIndex = _layoutDrawer.GetSelectIndex();
                _helper.PlaySound(catalog, _decideSeName, availableSounds: _availableSounds);
                _currentState = HudState.ObjectiveDetails;

                _maxObjectivePages = (int)Math.Ceiling((double)_currentQuest.Objectives.Count / MaxObjectivesPerPage);
                
                ShowObjectivesList();
            }

            if (_helper.RightButtonPressed())
            {
                _currentQuestListPageNum = _currentQuestListPageNum < _maxQuestPages
                    ? _currentQuestListPageNum + 1
                    : 1;
                
                _helper.PlaySound(catalog, _cursorSeName, availableSounds: _availableSounds);

                ShowQuestsList();
            }

            if (_helper.LeftButtonPressed())
            {
                _currentQuestListPageNum = _currentQuestListPageNum > 1
                    ? _currentQuestListPageNum - 1
                    : _maxQuestPages;
                
                _helper.PlaySound(catalog, _cursorSeName, availableSounds: _availableSounds);

                ShowQuestsList();
            }

            if (_helper.CancelButtonPressed())
            {
                _helper.PlaySound(catalog, _cancelSeName, availableSounds: _availableSounds);
                _currentState = HudState.FilterSelect;

                ReleaseLayout();
                SetupLayout(_questTypeSelection);
                _layoutDrawer.SetSelectIndex(_filterIndex);
                return;
            }
            
            if (_stopWatch.ElapsedSecond >= .5)
            {
                _stopWatch.Stop();
                _layoutReady = true;
            }
        }

        private void ObjectivesListChecks()
        {
            if (_helper.CancelButtonPressed())
            {
                _helper.PlaySound(catalog, _cancelSeName, availableSounds: _availableSounds);
                _currentState = HudState.QuestList;

                _currentObjectiveListPageNum = 1;

                ShowQuestsList();
                
                _layoutDrawer.SetSelectIndex(_selectedQuestIndex);
            }

            if (_helper.RightButtonPressed())
            {
                _currentObjectiveListPageNum = _currentObjectiveListPageNum < _maxObjectivePages
                    ? _currentObjectiveListPageNum + 1
                    : 1;
                
                _helper.PlaySound(catalog, _cursorSeName, availableSounds: _availableSounds);
                
                ShowObjectivesList();
            }

            if (_helper.LeftButtonPressed())
            {
                _currentObjectiveListPageNum = _currentObjectiveListPageNum > 1
                    ? _currentObjectiveListPageNum - 1
                    : _maxObjectivePages;
                
                _helper.PlaySound(catalog, _cursorSeName, availableSounds: _availableSounds);

                ShowObjectivesList();
            }

            SetObjectiveDetails();
        }

        private void ShowQuestsList()
        {
            List<QuestChunk> questsToShow;

            switch (_selectedFilter)
            {
                case "Active":
                    questsToShow = _quests.Where(x => x.Active && !x.Complete).ToList();
                    break;
                case "Main":
                    questsToShow = _quests.Where(x => x.Active && !x.Complete && x.Type == "Main").ToList();
                    break;
                case "Side":
                    questsToShow = _quests.Where(x => x.Active && !x.Complete && x.Type == "Side").ToList();
                    break;
                case "Repeatable":
                    questsToShow = _quests.Where(x => x.Active && x.Repeatable).ToList();
                    break;
                case "Other":
                    questsToShow = _quests.Where(x => x.Active && x.Type != "Main" && x.Type != "Side").ToList();
                    break;
                default:
                    questsToShow = _quests.Where(x => x.Active && x.Complete).ToList();
                    break;
            }
            
            if (questsToShow.Count <= MaxQuestsPerPage)
            {
                _pageLabel.text = "";
                _currentPageNumMenuItem.text = "";
                _pageSeparator.text = "";
                _maxPageNumMenuItem.text = "";
            }
            else
            {
                _pageLabel.text = "Page:";
                _currentPageNumMenuItem.text = _currentQuestListPageNum.ToString();
                _pageSeparator.text = "/";
                _maxPageNumMenuItem.text = _maxQuestPages.ToString();
            }

            questsToShow = questsToShow.OrderBy(x => x.Title).Skip(MaxQuestsPerPage * (_currentQuestListPageNum - 1)).Take(MaxQuestsPerPage).ToList();

            if (_questListContainer == null)
            {
                _helper.PushLog("Quest list container is null");
                return;
            }
            
            _questListContainer.subItems = questsToShow.Any()
                ? questsToShow.Select(x => CreateMenuItem(x.Title)).ToList()
                : new List<MenuItem> { CreateMenuItem("") };
            
            _pageLabel.PropertyChanged?.Invoke();
            _currentPageNumMenuItem.PropertyChanged?.Invoke();
            _pageSeparator.PropertyChanged?.Invoke();
            _maxPageNumMenuItem.PropertyChanged?.Invoke();

            ReleaseLayout();
            SetupLayout(_questList);

            _stopWatch.Reset();
            _stopWatch.Start();
        }

        private void SetQuestDetails()
        {
            // This method updates the details pane of the quest layout with the currently-highlighted quest

            if (!_questListContainer.subItems.Any())
            {
                return;
            }

            if (_questListContainer.subItems.Count == 1 && string.IsNullOrWhiteSpace(_questListContainer.subItems.First().name))
            {
                _questTitle.text = "";
                _questDescription.text = "There are no quests";
                _questGiverLabel.text = "";
                _questGiver.text = "";
                _viewObjectiveDetails.text = "";
                _plusAdditionalObjectives.text = "";
                _questObjective1.text = "";
                _questObjective1Status.text = "";
                _questObjective2.text = "";
                _questObjective2Status.text = "";
                _questObjective3.text = "";
                _questObjective3Status.text = "";
                _questObjective4.text = "";
                _questObjective4Status.text = "";
                _questReward1.text = "";
                _questReward2.text = "";
                _questReward3.text = "";
                _questReward4.text = "";
                _questReward5.text = "";
                _questReward6.text = "";
                _pageLabel.text = "";
                _currentPageNumMenuItem.text = "";
                _pageSeparator.text = "";
                _maxPageNumMenuItem.text = "";

                _questTitle.PropertyChanged?.Invoke();
                _questDescription.PropertyChanged?.Invoke();
                _questGiverLabel.PropertyChanged?.Invoke();
                _questGiver.PropertyChanged?.Invoke();
                _viewObjectiveDetails.PropertyChanged?.Invoke();
                _plusAdditionalObjectives.PropertyChanged?.Invoke();
                _questObjective1.PropertyChanged?.Invoke();
                _questObjective1Status.PropertyChanged?.Invoke();
                _questObjective2.PropertyChanged?.Invoke();
                _questObjective2Status.PropertyChanged?.Invoke();
                _questObjective3.PropertyChanged?.Invoke();
                _questObjective3Status.PropertyChanged?.Invoke();
                _questObjective4.PropertyChanged?.Invoke();
                _questObjective4Status.PropertyChanged?.Invoke();
                _questReward1.PropertyChanged?.Invoke();
                _questReward2.PropertyChanged?.Invoke();
                _questReward3.PropertyChanged?.Invoke();
                _questReward4.PropertyChanged?.Invoke();
                _questReward5.PropertyChanged?.Invoke();
                _questReward6.PropertyChanged?.Invoke();
                _pageLabel.PropertyChanged?.Invoke();
                _currentPageNumMenuItem.PropertyChanged?.Invoke();
                _pageSeparator.PropertyChanged?.Invoke();
                _maxPageNumMenuItem.PropertyChanged?.Invoke();

                return;
            }

            var quest = _quests.FirstOrDefault(x => x.Title == _layoutDrawer.GetSelectMenuItem()?.name);

            if (quest == null)
            {
                return;
            }

            _currentQuest = quest;
            var questTypeChunk = _settings.CustomQuestTypes.FirstOrDefault(x => x.TypeName == quest.Type);
            
            _questTitle.text = $"{quest.Title} - {quest.Type}";

            if (questTypeChunk != null && !string.IsNullOrWhiteSpace(questTypeChunk.Colour))
            {
                _questTitle.textColor = questTypeChunk.Colour;
            }
            else
            {
                _questTitle.textColor = "#FFFFFFFF";
            }
            
            _questDescription.text = quest.Description;

            SetupQuestGiverDetails();
            
            _viewObjectiveDetails.text = "Select quest to view objective details";
            SetupQuestObjectivesDisplay();
            _plusAdditionalObjectives.text = _currentQuest?.Objectives.Count > 4
                ? GetAdditionalObjectivesText()
                : "";

            SetupQuestRewardsDisplay();
            
            _questTitle.PropertyChanged?.Invoke();
            _questDescription.PropertyChanged?.Invoke();
            _viewObjectiveDetails.PropertyChanged?.Invoke();
            _plusAdditionalObjectives.PropertyChanged?.Invoke();
        }

        private void SetupQuestGiverDetails()
        {
            if (string.IsNullOrWhiteSpace(_currentQuest.QuestGiver))
            {
                _questDescriptionContainer.size = new Vector2(812, 84);
                _questDescription.size = new Vector2(789, 60);

                _questGiverLabel.text = "";
                _questGiver.text = "";
            }
            else
            {
                _questDescriptionContainer.size = new Vector2(577, 84);
                _questDescription.size = new Vector2(554, 60);

                _questGiverLabel.text = "Quest given by:";
                _questGiver.text = _currentQuest.QuestGiver;
            }

            _questDescriptionContainer.PropertyChanged?.Invoke();
            _questDescription.PropertyChanged?.Invoke();
            _questGiverLabel.PropertyChanged?.Invoke();
            _questGiver.PropertyChanged?.Invoke();
        }

        private string GetAdditionalObjectivesText()
        {
            var remainingObjectives = _currentQuest.Objectives.Count - 4;

            return remainingObjectives == 1
                ? "+1 more objective"
                : $"+{remainingObjectives} more objectives";
        }

        private void SetupQuestObjectivesDisplay()
        {
            var objectiveMenuItems = new List<MenuItem>
                { _questObjective1, _questObjective2, _questObjective3, _questObjective4 };

            var objectiveStatusMenuItems = new List<MenuItem>
                { _questObjective1Status, _questObjective2Status, _questObjective3Status, _questObjective4Status };

            var orderedObjectives = _currentQuest?.Objectives
                                        .OrderByDescending(x => x.Active && !x.Complete)
                                        .ThenBy(x => x.Requirement)
                                        .ToList()
                                    ?? new List<QuestObjectiveChunk>();
            
            if (_settings.ObjectiveSettings.HideUpcoming)
            {
                orderedObjectives = orderedObjectives.Where(x => x.Active).ToList();
            }

            orderedObjectives = orderedObjectives.Take(objectiveMenuItems.Count).ToList();

            for (var i = 0; i < objectiveMenuItems.Count; i++)
            {
                if (i >= orderedObjectives.Count)
                {
                    objectiveMenuItems[i].text = "";
                    objectiveMenuItems[i].textColor = "#FFFFFFFF";
                    objectiveStatusMenuItems[i].text = "";
                    objectiveStatusMenuItems[i].textColor = "#FFFFFFFF";
                    
                    objectiveMenuItems[i].PropertyChanged?.Invoke();
                    objectiveStatusMenuItems[i].PropertyChanged?.Invoke();
                    continue;
                }
                
                if (!orderedObjectives[i].Active)
                {
                    objectiveMenuItems[i].text = "??????";
                    objectiveMenuItems[i].textColor = _settings.ObjectiveSettings.UpcomingColour;
                    objectiveStatusMenuItems[i].text = "";
                }
                else
                {
                    objectiveMenuItems[i].text = orderedObjectives[i].Requirement;
                    objectiveStatusMenuItems[i].text = orderedObjectives[i].Complete
                        ? "Complete"
                        : "Active";
                    
                    var colour = orderedObjectives[i].Complete
                        ? _settings.ObjectiveSettings.CompleteColour
                        : _settings.ObjectiveSettings.ActiveColour;

                    objectiveMenuItems[i].textColor = colour;
                    objectiveStatusMenuItems[i].textColor = colour;
                }
                
                objectiveMenuItems[i].PropertyChanged?.Invoke();
                objectiveStatusMenuItems[i].PropertyChanged?.Invoke();
            }
        }

        private void SetupQuestRewardsDisplay()
        {
            var rewardMenuItems = new List<MenuItem>
                { _questReward1, _questReward2, _questReward3, _questReward4, _questReward5, _questReward6 };

            var questRewards = _currentQuest?.Rewards.OrderBy(x => x.Type).ToList() ?? new List<RewardChunk>();
            
            for (var i = 0; i < rewardMenuItems.Count; i++)
            {
                if (i >= questRewards.Count)
                {
                    rewardMenuItems[i].text = "";
                    rewardMenuItems[i].PropertyChanged?.Invoke();
                    continue;
                }

                rewardMenuItems[i].text = GetRewardDisplay(questRewards[i]);
                rewardMenuItems[i].PropertyChanged?.Invoke();
            }
        }

        private void ShowObjectivesList()
        {
            var objectivesToShow = _currentQuest.Objectives
                .OrderByDescending(x => x.Active && !x.Complete)
                .ThenBy(x => x.Requirement)
                .ToList();

            if (objectivesToShow.Count <= MaxObjectivesPerPage)
            {
                _objectivePageLabel.text = "";
                _objectiveCurrentPageNum.text = "";
                _objectivePageSeparator.text = "";
                _objectiveMaxPageNum.text = "";
            }
            else
            {
                _objectivePageLabel.text = "Page:";
                _objectiveCurrentPageNum.text = _currentObjectiveListPageNum.ToString();
                _objectivePageSeparator.text = "/";
                _objectiveMaxPageNum.text = _maxObjectivePages.ToString();
            }

            if (_settings.ObjectiveSettings.HideUpcoming)
            {
                objectivesToShow = objectivesToShow.Where(x => x.Active).ToList();
            }

            objectivesToShow = objectivesToShow
                .Skip(MaxObjectivesPerPage * (_currentObjectiveListPageNum - 1))
                .Take(MaxObjectivesPerPage)
                .ToList();

            var objectiveMenuItems = new List<MenuItem>();

            foreach (var objective in objectivesToShow)
            {
                if (!objective.Active)
                {
                    objectiveMenuItems.Add(CreateMenuItem("??????", true, objective.Requirement));
                    continue;
                }

                var titleToUse = string.IsNullOrWhiteSpace(objective.ReferenceName) ? objective.Requirement : objective.ReferenceName;
                objectiveMenuItems.Add(CreateMenuItem(titleToUse, objective.Complete));
            }
            
            _objectivesListContainer.subItems = objectiveMenuItems.ToList();
            
            _objectivePageLabel.PropertyChanged?.Invoke();
            _objectiveCurrentPageNum.PropertyChanged?.Invoke();
            _objectivePageSeparator.PropertyChanged?.Invoke();
            _objectiveMaxPageNum.PropertyChanged?.Invoke();

            ReleaseLayout();
            SetupLayout(_objectiveDetails);
        }

        private void SetObjectiveDetails()
        {
            var objective = _currentQuest.Objectives.FirstOrDefault(x => x.Requirement == _layoutDrawer.GetSelectMenuItem()?.name)
                ?? _currentQuest.Objectives.FirstOrDefault(x => x.ReferenceName == _layoutDrawer.GetSelectMenuItem()?.name);

            if (objective == null)
            {
                return;
            }

            var objectiveProgressRefMenuItems = new List<MenuItem>
                { _objectiveProgressRef1, _objectiveProgressRef2, _objectiveProgressRef3, _objectiveProgressRef4 };

            var objectiveProgressMenuItems = new List<MenuItem>
                { _objectiveProgress1, _objectiveProgress2, _objectiveProgress3, _objectiveProgress4 };
            
            var questTypeChunk = _settings.CustomQuestTypes.FirstOrDefault(x => x.TypeName == _currentQuest.Type);

            if (questTypeChunk != null && !string.IsNullOrWhiteSpace(questTypeChunk.Colour))
            {
                _objectivesQuestTitle.textColor = questTypeChunk.Colour;
            }
            else
            {
                _objectivesQuestTitle.textColor = "#FFFFFFFF";
            }
            
            _objectivesQuestTitle.text = _currentQuest.Title;

            if (!objective.Active)
            {
                _objectiveDescription.text = "This objective isn't active yet";
                _objectiveStatus.text = "Upcoming";

                for (var i = 0; i < objectiveProgressRefMenuItems.Count; i++)
                {
                    objectiveProgressRefMenuItems[i].text = "";
                    objectiveProgressMenuItems[i].text = "";

                    objectiveProgressRefMenuItems[i].PropertyChanged?.Invoke();
                    objectiveProgressMenuItems[i].PropertyChanged?.Invoke();
                }

                _objectiveDescription.PropertyChanged?.Invoke();
                _objectiveStatus.PropertyChanged?.Invoke();
                _objectivesQuestTitle.PropertyChanged?.Invoke();
                return;
            }

            var conditions = objective.CompletionConditions;
            
            for (var i = 0; i < objectiveProgressRefMenuItems.Count; i++)
            {
                if (i >= conditions.Count)
                {
                    objectiveProgressRefMenuItems[i].text = "";
                    objectiveProgressMenuItems[i].text = "";
                    
                    objectiveProgressRefMenuItems[i].PropertyChanged?.Invoke();
                    objectiveProgressMenuItems[i].PropertyChanged?.Invoke();
                    continue;
                }

                objectiveProgressRefMenuItems[i].text = conditions[i].Reference;
                objectiveProgressMenuItems[i].text = GetConditionProgressDisplay(conditions[i]);
                
                objectiveProgressRefMenuItems[i].PropertyChanged?.Invoke();
                objectiveProgressMenuItems[i].PropertyChanged?.Invoke();
            }
            
            _objectiveDescription.text = objective.Requirement;
            _objectiveStatus.text = objective.Complete ? "Complete" : "Active";
            
            _objectivesQuestTitle.PropertyChanged?.Invoke();
            _objectiveDescription.PropertyChanged?.Invoke();
            _objectiveStatus.PropertyChanged?.Invoke();
        }

        private string GetConditionProgressDisplay(ConditionChunk condition)
        {
            switch (condition.Type)
            {
                case ConditionType.Switch:
                    return GetSwitchConditionProgress(condition) ? "Complete" : "In progress";
                
                case ConditionType.Variable:
                    return $"{GetVariableConditionProgress(condition)} / {condition.VariableValue}";
                
                case ConditionType.Item:
                    return $"{GetItemConditionProgress(condition)} / {condition.ItemQuantity}";
                
                case ConditionType.Level:
                    return GetLevelConditionProgress(condition) ? "Complete" : "In progress";
                
                default:
                    return string.Empty;
            }
        }
        
        private bool GetSwitchConditionProgress(ConditionChunk condition)
        {
            return _currentQuest.Complete || _system.GetSwitch(condition.SwitchName);
        }

        private double GetVariableConditionProgress(ConditionChunk condition)
        {
            if (_currentQuest.Complete)
            {
                return (double)condition.VariableValue;
            }
            
            var currentValue = _system.GetVariable(condition.VariableName);

            return currentValue >= (double)condition.VariableValue
                ? (double)condition.VariableValue
                : currentValue;

        }

        private int GetItemConditionProgress(ConditionChunk condition)
        {
            if (_currentQuest.Complete)
            {
                return condition.ItemQuantity;
            }
            
            var item = _party.Items.FirstOrDefault(x => x.item.Name == condition.ItemName);

            if (item == null)
            {
                return 0;
            }

            return item.num < condition.ItemQuantity 
                ? item.num 
                : condition.ItemQuantity;
        }

        private bool GetLevelConditionProgress(ConditionChunk condition)
        {
            return _currentQuest.Complete || _party.Players.Any(x => x.level >= condition.Level);
        }

        private void SetupLayout(LayoutNode node)
        {
            if (node == null)
            {
                return;
            }

            _layoutDrawer = new LayoutDrawer(GameMain.instance, catalog, node);
            _layoutDrawer.Show();

            _layoutDrawer.SetSelectIndex(0);
        }

        private void ReleaseLayout()
        {
            if (_layoutDrawer == null)
            {
                return;
            }

            _layoutDrawer.Release();
            _layoutDrawer = null;
            _layoutReady = false;
        }

        private void HandleGameSave()
        {
            var saveDataExtraChunk = new ExtraChunk(_saveDataChunkId);
            var saveDataChunk = new SaveDataChunk
            {
                QuestsGuid = Guid.NewGuid(),
                PlayTime = mapScene.owner.data.system.playTime
            };

            catalog.addItem(saveDataExtraChunk);
            
            saveDataExtraChunk.writeChunk(saveDataChunk);

            foreach (var quest in _quests)
            {
                var newQuestExtraChunk = new ExtraChunk(saveDataChunk.QuestsGuid);

                catalog.addItem(newQuestExtraChunk);
                
                newQuestExtraChunk.writeChunk(quest);
            }
            
            _helper.PushLog("Quest data has been updated");
        }

        private void InitialiseChunkData()
        {
            _settings = _helper.GetChunkData<SettingsChunk>(catalog, _settingsChunkId) ?? new SettingsChunk();
            _settings.CustomQuestTypes = _helper.GetChunkList<CustomQuestTypeChunk>(catalog, _settings.CustomQuestTypesChunkId);
            _settings.CustomCurrency = _helper.GetChunkData<CustomCurrencyChunk>(catalog, _settings.CustomCurrencyChunkId) ?? new CustomCurrencyChunk();
            _settings.BannerSettings = _helper.GetChunkData<BannerSettingsChunk>(catalog, _settings.BannerSettingsChunkId) ?? new BannerSettingsChunk();
            _settings.ObjectiveSettings = _helper.GetChunkData<ObjectiveSettingsChunk>(catalog, _settings.ObjectiveSettingsChunkId)
                                          ?? new ObjectiveSettingsChunk();

            var questChunkIdToUse = _questChunkId;
            var saveDataChunks = _helper.GetChunkList<SaveDataChunk>(catalog, _saveDataChunkId).ToList();
            var chunkToUse = saveDataChunks.FirstOrDefault(x => Math.Abs(x.PlayTime - mapScene.owner.data.system.playTime) <= 1);

            if (chunkToUse != null)
            {
                questChunkIdToUse = chunkToUse.QuestsGuid;
            }

            _quests = _helper.GetChunkList<QuestChunk>(catalog, questChunkIdToUse).OrderBy(x => x.Title).ToList();

            var allQuests = _helper.GetChunkList<QuestChunk>(catalog, _questChunkId);

            var newQuestStartConditionIds = allQuests.Select(x => x.StartConditionsId).Except(_quests.Select(x => x.StartConditionsId)).ToList();

            if (newQuestStartConditionIds.Any())
            {
                foreach (var newStartId in newQuestStartConditionIds)
                {
                    var quest = allQuests.First(x => x.StartConditionsId == newStartId);

                    _quests.Add(quest);
                }
            }

            foreach (var quest in _quests)
            {
                quest.StartConditions = _helper.GetChunkList<ConditionChunk>(catalog, quest.StartConditionsId);
                quest.Rewards = _helper.GetChunkList<RewardChunk>(catalog, quest.RewardsId);
                quest.Objectives = _helper.GetChunkList<QuestObjectiveChunk>(catalog, quest.ObjectivesId);

                foreach (var objective in quest.Objectives)
                {
                    objective.StartConditions = _helper.GetChunkList<ConditionChunk>(catalog, objective.StartConditionsId);
                    objective.CompletionConditions = _helper.GetChunkList<ConditionChunk>(catalog, objective.CompletionConditionsId);
                    objective.Active = !objective.StartConditions.Any();
                }
            }
        }

        private void InitialiseSystem()
        {
            if (_system == null)
            {
                _system = GameMain.instance?.data?.system;
            }

            if (mapChr.isCommonEvent && mapScene == null)
            {
                mapScene = GameMain.instance?.mapScene;
                
            }
            
            if (_party == null)
            {
                _party = GameMain.instance?.data?.party;
            }
            
            if (!_isTestPlay && mapScene?.owner.data.system.playTime < 2 && !_cacheBusted)
            {
                CacheBustQuestBanners();
            }
        }

        private void CacheBustQuestBanners()
        {
            foreach (var quest in _quests)
            {
                quest.StartBannerShown = false;
                quest.CompleteBannerShown = false;
            }

            _cacheBusted = true;
        }
        
        private static MenuItem CreateMenuItem(string objectName, bool shouldBeGrey = false, string nameOverride = "")
        {
            var content = objectName;
            if (objectName.Length > 20)
            {
                content = objectName.Substring(0, 20);
                content += "...";
            }
            
            var subItems = new List<MenuItem>
            {
                new MenuItem
                {
                    layoutType = MenuItem.LayoutType.TEXT_PANEL,
                    itemType = MenuItem.ItemType.CONTAINER,
                    posType = MenuItem.PosType.MANUAL,
                    sizeType = MenuItem.SizeType.MANUAL,
                    name = string.IsNullOrWhiteSpace(nameOverride) ? objectName : nameOverride,
                    text = content,
                    textColor = shouldBeGrey ? "#808080FF" : "#FFFFFFFF",
                    SearchTag = objectName,
                    displayType = MenuItem.DisplayType.TEXT_WITH_ICON,
                    size = new Vector2(268, 40),
                    scale = new Vector2(1),
                    origin = MenuItem.Origin.TopLeft,
                    offset = new Vector2(0, 0),
                    useClipping = false,
                    useMultiLineText = false
                }
            };
            
            return new MenuItem
            {
                layoutType = MenuItem.LayoutType.MENU_SUB_CONTAINER,
                itemType = MenuItem.ItemType.CONTAINER,
                posType = MenuItem.PosType.MANUAL,
                sizeType = MenuItem.SizeType.MANUAL,
                name = string.IsNullOrWhiteSpace(nameOverride) ? objectName : nameOverride,
                displayType = MenuItem.DisplayType.TEXT_WITH_ICON,
                SearchTag = objectName,
                subItems = subItems,
                clippingWithParent = true
            };
        }

        private void SetupQuestFilterSelection()
        {
            if (_questTypeFilterOptions == null)
            {
                return;
            }

            _questTypeFilterOptions.subItems.Clear();
            
            var verticalSize = 241f;

            var usingOtherQuestTypes = _settings.CustomQuestTypes.Any(x => x.TypeName != "Main" && x.TypeName != "Side")
                                       && _quests.Any(x => x.Type != "Main" && x.Type != "Side");

            if (usingOtherQuestTypes)
            {
                _filterOptions.Insert(3, "Other");
                verticalSize += 38;
            }

            if (_quests.Any(x => x.Repeatable))
            {
                _filterOptions.Insert(3, "Repeatable");
                verticalSize += 38;
            }

            _questTypeFilterOptions.size = new Vector2(_questTypeFilterOptions.size.X, verticalSize);

            foreach (var filter in _filterOptions)
            {
                _questTypeFilterOptions.subItems.Add(new MenuItem
                {
                    layoutType = MenuItem.LayoutType.MENU_SUB_CONTAINER,
                    itemType = MenuItem.ItemType.CONTAINER,
                    posType = MenuItem.PosType.MANUAL,
                    sizeType = MenuItem.SizeType.MANUAL,
                    name = filter,
                    displayType = MenuItem.DisplayType.TEXT_WITH_ICON,
                    subItems = new List<MenuItem>
                    {
                        new MenuItem
                        {
                            layoutType = MenuItem.LayoutType.TEXT_PANEL,
                            itemType = MenuItem.ItemType.CONTAINER,
                            posType = MenuItem.PosType.MANUAL,
                            sizeType = MenuItem.SizeType.MANUAL,
                            name = filter,
                            text = filter,
                            textColor = "#FFFFFFFF",
                            displayType = MenuItem.DisplayType.TEXT_WITH_ICON,
                            size = new Vector2(268, 40),
                            scale = new Vector2(1),
                            origin = MenuItem.Origin.TopLeft,
                            offset = new Vector2(0, 0),
                            useClipping = false,
                            useMultiLineText = false
                        }
                    },
                    clippingWithParent = true
                });
            }
        }

        private void ShowMissingResourceWarningIfRequired()
        {
            if (_stopWatch.ElapsedSecond > 5)
            {
                _helper.PushLog("Unable to load one or more required resource", "Quest System");
                _helper.PushLog("The following could not be loaded:", "Quest System");
                foreach (var resource in _missingResources)
                {
                    _helper.PushLog(resource, "Quest System");
                }
                _stopWatch.Reset();
                return;
            }
                
            if (_stopWatch.ElapsedTick > 0)
            {
                return;
            }
                
            _stopWatch.Start();
        }
        
        private bool MissingRequiredData()
        {
            var resources = new List<object>
            {
                _questTypeSelection,
                _questBanner,
                _bannerTitle,
                _questList,
                _questTitle,
                _questDescriptionContainer,
                _questDescription,
                _questGiverLabel,
                _questGiver,
                _questObjective1,
                _questObjective1Status,
                _questObjective2,
                _questObjective2Status,
                _questObjective3,
                _questObjective3Status,
                _questObjective4,
                _questObjective4Status,
                _viewObjectiveDetails,
                _plusAdditionalObjectives,
                _questReward1,
                _questReward2,
                _questReward3,
                _questReward4,
                _questReward5,
                _questReward6,
                _pageLabel,
                _pageSeparator,
                _currentPageNumMenuItem,
                _maxPageNumMenuItem,
                _objectiveDetails,
                _objectivesListContainer,
                _objectivesQuestTitle,
                _objectiveDescription,
                _objectiveStatus,
                _objectiveProgressRef1,
                _objectiveProgressRef2,
                _objectiveProgressRef3,
                _objectiveProgressRef4,
                _objectiveProgress1,
                _objectiveProgress2,
                _objectiveProgress3,
                _objectiveProgress4,
                _objectivePageLabel,
                _objectivePageSeparator,
                _objectiveCurrentPageNum,
                _objectiveMaxPageNum
            };

            var resourceNames = new List<string>
            {
                "_questTypeSelection",
                "_questBanner",
                "_bannerTitle",
                "_questList",
                "_questTitle",
                "_questDescriptionContainer",
                "_questDescription",
                "_questGiverLabel",
                "_questGiver",
                "_questObjective1",
                "_questObjective1Status",
                "_questObjective2",
                "_questObjective2Status",
                "_questObjective3",
                "_questObjective3Status",
                "_questObjective4",
                "_questObjective4Status",
                "_viewObjectiveDetails",
                "_plusAdditionalObjectives",
                "_questReward1",
                "_questReward2",
                "_questReward3",
                "_questReward4",
                "_questReward5",
                "_questReward6",
                "_pageLabel",
                "_pageSeparator",
                "_currentPageNumMenuItem",
                "_maxPageNumMenuItem",
                "_objectiveDetails",
                "_objectivesListContainer",
                "_objectivesQuestTitle",
                "_objectiveDescription",
                "_objectiveStatus",
                "_objectiveProgressRef1",
                "_objectiveProgressRef2",
                "_objectiveProgressRef3",
                "_objectiveProgressRef4",
                "_objectiveProgress1",
                "_objectiveProgress2",
                "_objectiveProgress3",
                "_objectiveProgress4",
                "_objectivePageLabel",
                "_objectivePageSeparator",
                "_objectiveCurrentPageNum",
                "_objectiveMaxPageNum"
            };

            for (var i = 0; i < resources.Count; i++)
            {
                if (resources[i] == null)
                {
                    _missingResources.Add(resourceNames[i]);
                }
            }

            return _missingResources.Any();
        }

        private string GetRewardDisplay(RewardChunk reward)
        {
            switch (reward.Type)
            {
                case RewardType.Gold:
                    return $"Gold: {reward.Gold}{catalog.getGameSettings().glossary.moneyName}";
                case RewardType.CustomCurrency:
                    return $"{_settings.CustomCurrency.CurrencyName}: {reward.CustomCurrency}{_settings.CustomCurrency.CurrencyShortName}";
                case RewardType.Item:
                    return $"Item: {reward.ItemName} x{reward.ItemQuantity}";
                case RewardType.Equipment:
                    return $"Equipment: {reward.EquipmentName} x{reward.EquipmentQuantity}";
                case RewardType.Experience:
                    return $"Experience: {reward.Experience} Exp";
                case RewardType.Variable:
                    return $"{RewardChunk.GetVariableValue(reward.VariableValue)} {reward.VariableFriendlyName}";
                default:
                    return string.Empty;
            }
        }
    }

    #region Quest Chunks

    public class QuestChunk : IChunk
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public string Type { get; set; }
        public bool ShowStartBanner { get; set; }
        public bool StartBannerShown { get; set; }
        public bool ShowCompletedBanner { get; set; }
        public bool CompleteBannerShown { get; set; }
        public bool Repeatable { get; set; }
        public Guid StartConditionsId { get; set; }
        public Guid ObjectivesId { get; set; }
        public Guid RewardsId { get; set; }
        public string QuestGiver { get; set; }
        public bool Active { get; set; }
        public bool Complete { get; set; }
        public IList<ConditionChunk> StartConditions { get; set; } = new List<ConditionChunk>();
        public IList<QuestObjectiveChunk> Objectives { get; set; } = new List<QuestObjectiveChunk>();
        public IList<RewardChunk> Rewards { get; set; } = new List<RewardChunk>();

        public void load(BinaryReader reader)
        {
            Title = reader.ReadString();
            Description = reader.ReadString();
            Type = reader.ReadString();
            ShowStartBanner = reader.ReadBoolean();
            StartBannerShown = reader.ReadBoolean();
            ShowCompletedBanner = reader.ReadBoolean();
            CompleteBannerShown = reader.ReadBoolean();
            Repeatable = reader.ReadBoolean();
            StartConditionsId = new Guid(reader.ReadString());
            ObjectivesId = new Guid(reader.ReadString());
            RewardsId = new Guid(reader.ReadString());
            QuestGiver = reader.ReadString();
            Active = reader.ReadBoolean();
            Complete = reader.ReadBoolean();
        }

        public void save(BinaryWriter writer)
        {
            writer.Write(Title);
            writer.Write(Description);
            writer.Write(Type);
            writer.Write(ShowStartBanner);
            writer.Write(StartBannerShown);
            writer.Write(ShowCompletedBanner);
            writer.Write(CompleteBannerShown);
            writer.Write(Repeatable);
            writer.Write(StartConditionsId.ToString());
            writer.Write(ObjectivesId.ToString());
            writer.Write(RewardsId.ToString());
            writer.Write(QuestGiver);
            writer.Write(Active);
            writer.Write(Complete);
        }
    }

    public class ConditionChunk : IChunk
    {
        public ConditionType Type { get; set; }
        public string Reference { get; set; } = string.Empty;
        public string SwitchName { get; set; } = string.Empty;
        public string VariableName { get; set; } = string.Empty;
        public ComparisonType VariableComparisonType { get; set; }
        public decimal VariableValue { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int ItemQuantity { get; set; }
        public int Level { get; set; }
        public bool AutoRemoveItems { get; set; }

        public void load(BinaryReader reader)
        {
            Type = StringToCondition(reader.ReadString());
            Reference = reader.ReadString();
            SwitchName = reader.ReadString();
            VariableName = reader.ReadString();
            VariableComparisonType = StringToComparisonType(reader.ReadString());
            VariableValue = reader.ReadDecimal();
            ItemName = reader.ReadString();
            ItemQuantity = reader.ReadInt32();
            Level = reader.ReadInt32();
            AutoRemoveItems = reader.ReadBoolean();
        }

        public void save(BinaryWriter writer)
        {
            writer.Write(Type.ToString());
            writer.Write(Reference);
            writer.Write(SwitchName);
            writer.Write(VariableName);
            writer.Write(ComparisonTypeToString(VariableComparisonType));
            writer.Write(VariableValue);
            writer.Write(ItemName);
            writer.Write(ItemQuantity);
            writer.Write(Level);
            writer.Write(AutoRemoveItems);
        }

        private static ConditionType StringToCondition(string type)
        {
            switch (type.ToLower())
            {
                case "none":
                    return ConditionType.None;
                case "switch":
                    return ConditionType.Switch;
                case "variable":
                    return ConditionType.Variable;
                case "item":
                    return ConditionType.Item;
                case "level":
                    return ConditionType.Level;
                default: return ConditionType.None;
            }
        }

        private static ComparisonType StringToComparisonType(string comparisonType)
        {
            switch (comparisonType.ToLower())
            {
                case "equal to":
                    return ComparisonType.EqualTo;
                case "not equal to":
                    return ComparisonType.NotEqualTo;
                case "greater than":
                    return ComparisonType.GreaterThan;
                case "greater than or equal to":
                    return ComparisonType.GreaterThanOrEqual;
                case "less than":
                    return ComparisonType.LessThan;
                case "less than or equal to":
                    return ComparisonType.LessThanOrEqual;
                default: return ComparisonType.None;
            }
        }

        private static string ComparisonTypeToString(ComparisonType? comparisonType)
        {
            switch (comparisonType)
            {
                case ComparisonType.EqualTo:
                    return "equal to";
                case ComparisonType.NotEqualTo:
                    return "not equal to";
                case ComparisonType.GreaterThan:
                    return "greater than";
                case ComparisonType.GreaterThanOrEqual:
                    return "greater than or equal to";
                case ComparisonType.LessThan:
                    return "less than";
                case ComparisonType.LessThanOrEqual:
                    return "less than or equal to";
                default: return string.Empty;
            }
        }
    }

    public class QuestObjectiveChunk : IChunk
    {
        public string ReferenceName { get; set; }
        public string Requirement { get; set; }
        public bool Active { get; set; }
        public bool Complete { get; set; }
        public Guid StartConditionsId { get; set; }
        public IList<ConditionChunk> StartConditions { get; set; } = new List<ConditionChunk>();
        public Guid CompletionConditionsId { get; set; }
        public IList<ConditionChunk> CompletionConditions { get; set; } = new List<ConditionChunk>();

        public void load(BinaryReader reader)
        {
            ReferenceName = reader.ReadString();
            Requirement = reader.ReadString();
            Active = reader.ReadBoolean();
            Complete = reader.ReadBoolean();
            StartConditionsId = new Guid(reader.ReadString());
            CompletionConditionsId = new Guid(reader.ReadString());
        }

        public void save(BinaryWriter writer)
        {
            writer.Write(ReferenceName);
            writer.Write(Requirement);
            writer.Write(Active);
            writer.Write(Complete);
            writer.Write(StartConditionsId.ToString());
            writer.Write(CompletionConditionsId.ToString());
        }
    }

    public class RewardChunk : IChunk
    {
        public RewardType Type { get; set; }
        public int Gold { get; set; }
        public int CustomCurrency { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int ItemQuantity { get; set; }
        public string EquipmentName { get; set; } = string.Empty;
        public int EquipmentQuantity { get; set; }
        public int Experience { get; set; }
        public string VariableName { get; set; } = string.Empty;
        public string VariableFriendlyName { get; set; } = string.Empty;
        public decimal VariableValue { get; set; }

        public void load(BinaryReader reader)
        {
            Type = StringToRewardType(reader.ReadString());
            Gold = reader.ReadInt32();
            CustomCurrency = reader.ReadInt32();
            ItemName = reader.ReadString();
            ItemQuantity = reader.ReadInt32();
            EquipmentName = reader.ReadString();
            EquipmentQuantity = reader.ReadInt32();
            Experience = reader.ReadInt32();
            VariableName = reader.ReadString();
            VariableFriendlyName = reader.ReadString();
            VariableValue = reader.ReadDecimal();
        }

        public void save(BinaryWriter writer)
        {
            writer.Write(Type.ToString());
            writer.Write(Gold);
            writer.Write(CustomCurrency);
            writer.Write(ItemName);
            writer.Write(ItemQuantity);
            writer.Write(EquipmentName);
            writer.Write(EquipmentQuantity);
            writer.Write(Experience);
            writer.Write(VariableName);
            writer.Write(VariableFriendlyName);
            writer.Write(VariableValue);
        }

        private static RewardType StringToRewardType(string type)
        {
            switch (type)
            {
                case "Gold":
                    return RewardType.Gold;
                case "CustomCurrency":
                    return RewardType.CustomCurrency;
                case "Item":
                    return RewardType.Item;
                case "Equipment":
                    return RewardType.Equipment;
                case "Experience":
                    return RewardType.Experience;
                case "Variable":
                    return RewardType.Variable;
                default: throw new ArgumentException($"Can't parse {type} into a RewardType enum");
            }
        }

        public static decimal GetVariableValue(decimal value) => value % 1 == 0 ? decimal.Truncate(value) : value;
    }

    public class SaveDataChunk : IChunk
    {
        public Guid QuestsGuid { get; set; }
        public float PlayTime { get; set; }

        public void load(BinaryReader reader)
        {
            QuestsGuid = new Guid(reader.ReadString());
            PlayTime = (float)reader.ReadDecimal();
        }

        public void save(BinaryWriter writer)
        {
            writer.Write(QuestsGuid.ToString());
            writer.Write((decimal)PlayTime);
        }
    }

    #endregion

    #region Settings Chunks

    public class SettingsChunk : IChunk
    {
        public Guid CustomQuestTypesChunkId { get; set; }
        public Guid CustomCurrencyChunkId { get; set; }
        public Guid BannerSettingsChunkId { get; set; }
        public Guid ObjectiveSettingsChunkId { get; set; }
        // public bool DisplayQuestTracker { get; set; }
        public IList<CustomQuestTypeChunk> CustomQuestTypes { get; set; } = new List<CustomQuestTypeChunk>();
        public CustomCurrencyChunk CustomCurrency { get; set; } = new CustomCurrencyChunk();
        public BannerSettingsChunk BannerSettings { get; set; } = new BannerSettingsChunk();
        public ObjectiveSettingsChunk ObjectiveSettings { get; set; } = new ObjectiveSettingsChunk();

        public void load(BinaryReader reader)
        {
            CustomQuestTypesChunkId = new Guid(reader.ReadString());
            CustomCurrencyChunkId = new Guid(reader.ReadString());
            BannerSettingsChunkId = new Guid(reader.ReadString());
            ObjectiveSettingsChunkId = new Guid(reader.ReadString());
            // DisplayQuestTracker = reader.ReadBoolean();
        }

        public void save(BinaryWriter writer)
        {
            writer.Write(CustomQuestTypesChunkId.ToString());
            writer.Write(CustomCurrencyChunkId.ToString());
            writer.Write(BannerSettingsChunkId.ToString());
            writer.Write(ObjectiveSettingsChunkId.ToString());
            // writer.Write(DisplayQuestTracker);
        }
    }

    public class CustomQuestTypeChunk : IChunk
    {
        public string TypeName { get; set; }
        public string Colour { get; set; }

        public void load(BinaryReader reader)
        {
            TypeName = reader.ReadString();
            Colour = reader.ReadString() + "FF";
        }

        public void save(BinaryWriter writer)
        {
            writer.Write(TypeName);
            writer.Write(Colour);
        }
    }

    public class CustomCurrencyChunk : IChunk
    {
        public string VariableName { get; set; } = string.Empty;
        public string CurrencyName { get; set; } = string.Empty;
        public string CurrencyShortName { get; set; } = string.Empty;

        public void load(BinaryReader reader)
        {
            VariableName = reader.ReadString();
            CurrencyName = reader.ReadString();
            CurrencyShortName = reader.ReadString();
        }

        public void save(BinaryWriter writer)
        {
            writer.Write(VariableName);
            writer.Write(CurrencyName);
            writer.Write(CurrencyShortName);
        }
    }

    public class BannerSettingsChunk : IChunk
    {
        public bool QuestStartBannerEnabled { get; set; }
        public bool CustomiseStartBannerTitle { get; set; }
        public bool IncludeQuestTitleStartBannerTitle { get; set; }
        public string QuestStartBannerTitle { get; set; } = string.Empty;
        public bool QuestStartBannerPlayAudio { get; set; }
        public string QuestStartAudioName { get; set; } = string.Empty;
        public int QuestStartBannerDuration { get; set; } = 5;
        public int QuestStartBannerAudioVolume { get; set; } = 50;
        public int QuestStartBannerAudioTempoPitch { get; set; } = 100;

        public bool QuestCompleteBannerEnabled { get; set; }
        public bool CustomiseCompleteBannerTitle { get; set; }
        public bool IncludeQuestTitleCompleteBannerTitle { get; set; }
        public string QuestCompleteBannerTitle { get; set; } = string.Empty;
        public bool QuestCompleteBannerPlayAudio { get; set; }
        public string QuestCompleteAudioName { get; set; } = string.Empty;
        public int QuestCompleteBannerDuration { get; set; } = 5;
        public int QuestCompleteBannerAudioVolume { get; set; } = 50;
        public int QuestCompleteBannerAudioTempoPitch { get; set; } = 50;

        public void load(BinaryReader reader)
        {
            QuestStartBannerEnabled = reader.ReadBoolean();
            CustomiseStartBannerTitle = reader.ReadBoolean();
            IncludeQuestTitleStartBannerTitle = reader.ReadBoolean();
            QuestStartBannerTitle = reader.ReadString();
            QuestStartBannerPlayAudio = reader.ReadBoolean();
            QuestStartAudioName = reader.ReadString();
            QuestStartBannerDuration = reader.ReadInt32();
            QuestStartBannerAudioVolume = reader.ReadInt32();
            QuestStartBannerAudioTempoPitch = reader.ReadInt32();

            QuestCompleteBannerEnabled = reader.ReadBoolean();
            CustomiseCompleteBannerTitle = reader.ReadBoolean();
            IncludeQuestTitleCompleteBannerTitle = reader.ReadBoolean();
            QuestCompleteBannerTitle = reader.ReadString();
            QuestCompleteBannerPlayAudio = reader.ReadBoolean();
            QuestCompleteAudioName = reader.ReadString();
            QuestCompleteBannerDuration = reader.ReadInt32();
            QuestCompleteBannerAudioVolume = reader.ReadInt32();
            QuestCompleteBannerAudioTempoPitch = reader.ReadInt32();
        }

        public void save(BinaryWriter writer)
        {
            writer.Write(QuestStartBannerEnabled);
            writer.Write(CustomiseStartBannerTitle);
            writer.Write(IncludeQuestTitleStartBannerTitle);
            writer.Write(QuestStartBannerTitle);
            writer.Write(QuestStartBannerPlayAudio);
            writer.Write(QuestStartAudioName);
            writer.Write(QuestStartBannerDuration);
            writer.Write(QuestStartBannerAudioVolume);
            writer.Write(QuestStartBannerAudioTempoPitch);

            writer.Write(QuestCompleteBannerEnabled);
            writer.Write(CustomiseCompleteBannerTitle);
            writer.Write(IncludeQuestTitleCompleteBannerTitle);
            writer.Write(QuestCompleteBannerTitle);
            writer.Write(QuestCompleteBannerPlayAudio);
            writer.Write(QuestCompleteAudioName);
            writer.Write(QuestCompleteBannerDuration);
            writer.Write(QuestCompleteBannerAudioVolume);
            writer.Write(QuestCompleteBannerAudioTempoPitch);
        }
    }
    
    public class ObjectiveSettingsChunk : IChunk
    {
        public string ActiveColour { get; set; } = "#FFFFFFFF";
        public string CompleteColour { get; set; } = "#BBB7B7FF";
        public string UpcomingColour { get; set; } = "#BBB7B7FF";
        public bool HideUpcoming { get; set; }
        public bool ShowProgressBar { get; set; }

        public void load(BinaryReader reader)
        {
            ActiveColour = reader.ReadString() + "FF";
            CompleteColour = reader.ReadString() + "FF";
            UpcomingColour = reader.ReadString() + "FF";
            HideUpcoming = reader.ReadBoolean();
            ShowProgressBar = reader.ReadBoolean();
        }

        public void save(BinaryWriter writer)
        {
            writer.Write(ActiveColour);
            writer.Write(CompleteColour);
            writer.Write(UpcomingColour);
            writer.Write(HideUpcoming);
            writer.Write(ShowProgressBar);
        }
    }

    #endregion

    #region Enums

    public enum ConditionType
    {
        None,
        Switch,
        Variable,
        Item,
        Level
    }

    public enum ComparisonType
    {
        None,
        EqualTo,
        NotEqualTo,
        GreaterThan,
        GreaterThanOrEqual,
        LessThan,
        LessThanOrEqual
    }

    public enum RewardType
    {
        Gold,
        CustomCurrency,
        Item,
        Equipment,
        Experience,
        Variable,
        None
    }

    #endregion
}