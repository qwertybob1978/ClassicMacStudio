/* The cooperative kernel behind FreeRTOS.h, task.h, queue.h and semphr.h of this folder. */
#include <exec/types.h>
#include <exec/tasks.h>
#include <dos/dos.h>
#include <proto/exec.h>
#include <proto/dos.h>
#include <proto/graphics.h>
#include <stdlib.h>
#include <string.h>

#include "FreeRTOS.h"
#include "task.h"
#include "queue.h"
#include "semphr.h"

#define MAX_TASKS 16
#define FILL 0xA5

struct PanelsTask {
    int used, dead;
    void *sp;                         /* saved stack pointer while another task runs */
    unsigned char *stack;
    unsigned long stack_bytes;
    char name[16];
    TaskFunction_t function;
    void *parameter, *local;
    UBaseType_t priority, number;
    TickType_t wake;
    int delayed;
    unsigned long run_time;
};

struct PanelsQueue {
    unsigned length, size, head, count;
    unsigned char data[1];
};

struct PanelsMutex {
    struct PanelsTask *owner;
    unsigned depth;
};

static struct PanelsTask tasks[MAX_TASKS];
static struct PanelsTask *current;
static void *scheduler_sp;
static int running;
static UBaseType_t numbers;
static unsigned long total_run_time, idle_run_time;

/* switch_stack(&old_sp, new_sp): saves the registers C expects to keep, changes stacks, restores. */
void panels_switch_stack(void **save, void *next);
__asm__(
    "    .text\n"
    "    .even\n"
    "    .globl _panels_switch_stack\n"
    "_panels_switch_stack:\n"
    "    movem.l d2-d7/a2-a6,-(sp)\n"
    "    move.l  48(sp),a0\n"
    "    move.l  52(sp),d0\n"
    "    move.l  sp,(a0)\n"
    "    move.l  d0,sp\n"
    "    movem.l (sp)+,d2-d7/a2-a6\n"
    "    rts\n");

void *pvPortMalloc(size_t size) { return malloc(size); }
void vPortFree(void *block) { free(block); }

TickType_t xTaskGetTickCount(void)
{
    struct DateStamp stamp;
    static TickType_t first;
    TickType_t now;
    DateStamp(&stamp);
    now = (TickType_t)stamp.ds_Minute * 3000UL + (TickType_t)stamp.ds_Tick;   /* wraps at midnight with the minutes */
    if (first == 0) first = now;
    return now - first;
}

static void yield(void)
{
    panels_switch_stack(&current->sp, scheduler_sp);
}

static void task_start(void)
{
    current->function(current->parameter);
    vTaskDelete(NULL);
}

BaseType_t xTaskCreate(TaskFunction_t function, const char *name, unsigned stack_words, void *parameter,
                       UBaseType_t priority, TaskHandle_t *handle)
{
    struct PanelsTask *task = NULL;
    unsigned long bytes = (unsigned long)stack_words * 8UL;
    unsigned long *sp;
    int i;
    for (i = 0; i < MAX_TASKS; ++i)
        if (!tasks[i].used) { task = &tasks[i]; break; }
    if (task == NULL) return pdFAIL;
    if (bytes < 16384UL) bytes = 16384UL;
    if (task->stack != NULL) free(task->stack);             /* the stack of the task that had this place */
    memset(task, 0, sizeof *task);
    task->stack = malloc(bytes);
    if (task->stack == NULL) return pdFAIL;
    memset(task->stack, FILL, bytes);
    task->stack_bytes = bytes;
    task->function = function;
    task->parameter = parameter;
    task->priority = priority;
    task->number = ++numbers;
    strncpy(task->name, name, sizeof task->name - 1);
    sp = (unsigned long *)(task->stack + (bytes & ~3UL));
    *--sp = 0;                                             /* where task_start would return to */
    *--sp = (unsigned long)task_start;                     /* "rts" of panels_switch_stack */
    for (i = 0; i < 11; ++i) *--sp = 0;                    /* d2-d7/a2-a6 */
    task->sp = sp;
    task->used = 1;
    if (handle != NULL) *handle = task;
    return pdPASS;
}

void vTaskDelete(TaskHandle_t task)
{
    if (task == NULL) task = current;
    if (task == NULL) return;
    task->used = 0;                  /* its stack is freed when the place is used again */
    if (task == current) yield();    /* never comes back */
}

void vTaskDelay(TickType_t ticks)
{
    if (current == NULL) return;
    current->wake = xTaskGetTickCount() + ticks;
    current->delayed = 1;
    yield();
}

/* Runs on the process stack. Higher priority goes first; tasks of one priority take turns. */
void vTaskStartScheduler(void)
{
    struct Task *self = FindTask(NULL);
    APTR lower = self->tc_SPLower, upper = self->tc_SPUpper;
    int last[4] = { 0, 0, 0, 0 };
    running = 1;
    while (running) {
        TickType_t now = xTaskGetTickCount();
        struct PanelsTask *next = NULL;
        int i, step, best = -1;
        for (i = 0; i < MAX_TASKS; ++i) {
            struct PanelsTask *task = &tasks[i];
            if (!task->used) continue;
            if (task->delayed && (long)(now - task->wake) >= 0) task->delayed = 0;
            if (!task->delayed && (int)task->priority > best) best = (int)task->priority;
        }
        if (best >= 0) {
            for (step = 1; step <= MAX_TASKS && next == NULL; ++step) {
                i = (last[best & 3] + step) % MAX_TASKS;
                if (tasks[i].used && !tasks[i].delayed && (int)tasks[i].priority == best) next = &tasks[i];
            }
            last[best & 3] = (int)(next - tasks);
        }
        if (next == NULL) {
            WaitTOF();                                     /* everyone waits: give the machine back for a frame */
            idle_run_time += xTaskGetTickCount() - now;
        } else {
            current = next;
            /* The stack bounds Exec knows follow the task, for anything that checks them. */
            self->tc_SPLower = next->stack;
            self->tc_SPUpper = next->stack + next->stack_bytes;
            panels_switch_stack(&scheduler_sp, next->sp);
            self->tc_SPLower = lower;
            self->tc_SPUpper = upper;
            current = NULL;
            next->run_time += xTaskGetTickCount() - now;
        }
        total_run_time += xTaskGetTickCount() - now;
    }
}

void vTaskEndScheduler(void)
{
    running = 0;
    if (current != NULL) yield();
}

void vTaskSetThreadLocalStoragePointer(TaskHandle_t task, int index, void *value)
{
    (void)index;
    if (task == NULL) task = current;
    if (task != NULL) task->local = value;
}

void *pvTaskGetThreadLocalStoragePointer(TaskHandle_t task, int index)
{
    (void)index;
    if (task == NULL) task = current;
    return task != NULL ? task->local : NULL;
}

static struct PanelsTask idle = { 1, 0, 0, 0, 0, "IDLE" };

TaskHandle_t xTaskGetIdleTaskHandle(void) { return &idle; }

static unsigned long unused_words(const struct PanelsTask *task)
{
    unsigned long i = 0;
    while (i < task->stack_bytes && task->stack[i] == FILL) ++i;
    return i / 2;
}

UBaseType_t uxTaskGetSystemState(TaskStatus_t *status, UBaseType_t count, unsigned long *total)
{
    UBaseType_t used = 0;
    int i;
    for (i = 0; i < MAX_TASKS && used < count; ++i) {
        struct PanelsTask *task = &tasks[i];
        if (!task->used) continue;
        status[used].xHandle = task;
        status[used].pcTaskName = task->name;
        status[used].xTaskNumber = task->number;
        status[used].eCurrentState = task == current ? eRunning : task->delayed ? eBlocked : eReady;
        status[used].uxCurrentPriority = task->priority;
        status[used].ulRunTimeCounter = task->run_time;
        status[used].usStackHighWaterMark = unused_words(task);
        ++used;
    }
    if (used < count) {
        memset(&status[used], 0, sizeof status[used]);
        status[used].xHandle = &idle;
        status[used].pcTaskName = idle.name;
        status[used].eCurrentState = eReady;
        status[used].ulRunTimeCounter = idle_run_time;
        ++used;
    }
    if (total != NULL) *total = total_run_time;
    return used;
}

QueueHandle_t xQueueCreate(UBaseType_t length, UBaseType_t item_size)
{
    struct PanelsQueue *queue = malloc(sizeof *queue + length * item_size);
    if (queue == NULL) return NULL;
    queue->length = (unsigned)length;
    queue->size = (unsigned)item_size;
    queue->head = queue->count = 0;
    return queue;
}

void vQueueDelete(QueueHandle_t queue) { free(queue); }

/* Waits by looking again every tick. A queue may only be deleted when no task is waiting on it. */
static int wait_until(TickType_t start, TickType_t ticks)
{
    if (current == NULL || ticks == 0) return 0;
    if (ticks != portMAX_DELAY && (TickType_t)(xTaskGetTickCount() - start) >= ticks) return 0;
    vTaskDelay(1);
    return 1;
}

static BaseType_t send(QueueHandle_t queue, const void *item, TickType_t ticks, int front)
{
    TickType_t start = xTaskGetTickCount();
    unsigned slot;
    while (queue->count == queue->length)
        if (!wait_until(start, ticks)) return pdFALSE;
    if (front) {
        queue->head = (queue->head + queue->length - 1) % queue->length;
        slot = queue->head;
    } else {
        slot = (queue->head + queue->count) % queue->length;
    }
    memcpy(queue->data + slot * queue->size, item, queue->size);
    ++queue->count;
    return pdTRUE;
}

BaseType_t xQueueSend(QueueHandle_t queue, const void *item, TickType_t ticks) { return send(queue, item, ticks, 0); }
BaseType_t xQueueSendToFront(QueueHandle_t queue, const void *item, TickType_t ticks) { return send(queue, item, ticks, 1); }

BaseType_t xQueueReceive(QueueHandle_t queue, void *item, TickType_t ticks)
{
    TickType_t start = xTaskGetTickCount();
    while (queue->count == 0)
        if (!wait_until(start, ticks)) {
            if (current != NULL && ticks == 0) vTaskDelay(0);     /* a program that only polls still lets the others run */
            return pdFALSE;
        }
    memcpy(item, queue->data + queue->head * queue->size, queue->size);
    queue->head = (queue->head + 1) % queue->length;
    --queue->count;
    return pdTRUE;
}

SemaphoreHandle_t xSemaphoreCreateRecursiveMutex(void) { return calloc(1, sizeof(struct PanelsMutex)); }

BaseType_t xSemaphoreTakeRecursive(SemaphoreHandle_t mutex, TickType_t ticks)
{
    TickType_t start = xTaskGetTickCount();
    while (mutex->depth != 0 && mutex->owner != current)
        if (mutex->owner != NULL && !mutex->owner->used) mutex->depth = 0;      /* ended while holding it */
        else if (!wait_until(start, ticks)) return pdFALSE;
    mutex->owner = current;
    ++mutex->depth;
    return pdTRUE;
}

BaseType_t xSemaphoreGiveRecursive(SemaphoreHandle_t mutex)
{
    if (mutex->depth == 0 || mutex->owner != current) return pdFALSE;
    --mutex->depth;
    return pdTRUE;
}
