; Context switching of the FreeRTOS port for 32-bit DOS programs, see port.c.
.386p
.model flat

extrn _port_old_tick    : dword
extrn _port_data_selector : word
extrn _port_code_selector : word
extrn _port_pending_ticks : dword
extrn _pxCurrentTCB     : dword
extrn port_tick_        : near
extrn port_tick_acknowledge_ : near
extrn vTaskSwitchContext_ : near

public port_tick_isr_
public vPortYield_
public port_first_task_

SAVE_CONTEXT macro
    pushad
    push ds
    push es
    push fs
    push gs
endm

RESTORE_CONTEXT macro
    pop gs
    pop fs
    pop es
    pop ds
    popad
endm

; The stack pointer is the first member of the task control block.
SWITCH_TASK macro
    mov eax, _pxCurrentTCB
    mov [eax], esp
    call vTaskSwitchContext_
    mov eax, _pxCurrentTCB
    mov esp, [eax]
endm

.code
; Without this, wasm makes the CS-relative references below offsets from the code segment instead of addresses.
assume cs:flat, ds:flat, es:flat, ss:flat

port_tick_isr_:
    SAVE_CONTEXT
    cld
    ; Interrupted code of this program, on a task's stack? Otherwise only count the tick.
    mov ax, ss
    cmp ax, cs:_port_data_selector
    jne foreign
    mov eax, [esp + 52]                 ; the CS of the interrupted code
    cmp ax, cs:_port_code_selector
    jne foreign

    mov ax, ss
    mov ds, ax
    mov es, ax
    call port_tick_acknowledge_
    test eax, eax
    jz no_chain
    pushfd
    call fword ptr _port_old_tick
    cli
no_chain:
    call port_tick_
    test eax, eax
    jz done
    SWITCH_TASK
done:
    RESTORE_CONTEXT
    iretd

foreign:
    mov ds, cs:_port_data_selector
    inc dword ptr _port_pending_ticks
    RESTORE_CONTEXT
    ; The old handler returns from the interrupt and acknowledges the controller.
    jmp fword ptr cs:_port_old_tick

; A task gives up the processor: the same frame as the interrupt's.
vPortYield_:
    pushfd
    push cs
    push offset yield_done
    cli
    SAVE_CONTEXT
    SWITCH_TASK
    RESTORE_CONTEXT
    iretd
yield_done:
    ret

port_first_task_:
    mov eax, _pxCurrentTCB
    mov esp, [eax]
    RESTORE_CONTEXT
    iretd

end
