-- S12: a VHDL-2008 conditional assignment inside a process is a multiplexer, not a black box.
library ieee;
use ieee.std_logic_1164.all;

entity s12_seq_conditional is
  port (s, a, b : in std_logic; y : out std_logic);
end entity;

architecture rtl of s12_seq_conditional is
begin
  process (s, a, b)
  begin
    y <= a when s = '1' else b;
  end process;
end architecture;
