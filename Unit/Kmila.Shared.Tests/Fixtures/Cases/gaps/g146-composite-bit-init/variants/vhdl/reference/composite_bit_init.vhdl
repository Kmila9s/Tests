-- G146 (extended): T'left of every scalar of a composite declared without :=.
library ieee;
use ieee.std_logic_1164.all;

entity composite_bit_init is
end entity composite_bit_init;

architecture sim of composite_bit_init is
  type bit_arr    is array (0 to 3) of bit;
  type bv_arr     is array (0 to 1) of bit_vector(2 downto 0);
  type sl_arr     is array (0 to 1) of std_logic;
  type bool_arr   is array (0 to 1) of boolean;
  type rec_t is record
    b  : bit;
    bv : bit_vector(1 downto 0);
    sl : std_logic;
    f  : boolean;
  end record;
  type rec_arr is array (0 to 1) of rec_t;
  subtype word_t  is bit_vector(3 downto 0);
  type bit2d      is array (0 to 1, 0 to 2) of bit;
  type slv_arr    is array (0 to 1) of std_logic_vector(1 downto 0);
  signal s_bit_arr : bit_arr;
  signal s_bv_arr  : bv_arr;
  signal s_sl_arr  : sl_arr;
  signal s_bool    : bool_arr;
  signal s_rec     : rec_t;
  signal s_rec_arr : rec_arr;
  signal s_word    : word_t;
  signal s_2d      : bit2d;
  signal s_slv_arr : slv_arr;
  -- projections GHDL dumps
  signal p_bit     : bit;
  signal p_bv      : bit_vector(2 downto 0);
  signal p_sl      : std_logic;
  signal p_bool    : boolean;
  signal p_rb      : bit;
  signal p_rbv     : bit_vector(1 downto 0);
  signal p_rsl     : std_logic;
  signal p_rf      : boolean;
  signal p_arb     : bit;
  signal p_arbv    : bit_vector(1 downto 0);
  signal p_2d      : bit;
  signal p_slv     : std_logic_vector(1 downto 0);
begin
  p_bit  <= s_bit_arr(2);
  p_bv   <= s_bv_arr(1);
  p_sl   <= s_sl_arr(0);
  p_bool <= s_bool(1);
  p_rb   <= s_rec.b;
  p_rbv  <= s_rec.bv;
  p_rsl  <= s_rec.sl;
  p_rf   <= s_rec.f;
  p_arb  <= s_rec_arr(1).b;
  p_arbv <= s_rec_arr(0).bv;
  p_2d   <= s_2d(1, 2);
  p_slv  <= s_slv_arr(0);
end architecture sim;
